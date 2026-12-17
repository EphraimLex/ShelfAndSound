# SQL Server database design

[Installation](../README.md) · [Domain model](CurrentArchitecture.md) · [Authentication and roles](AccessControl.md)

Shelf & Sound uses a relational SQL Server database. The API maps C# entities to tables with Entity Framework Core. `ShelfAndSoundDbContext` inherits from `IdentityDbContext<IdentityUser>`, so the library and Identity share the same user IDs. EF Core applies migrations to create the schema.

| Group | Tables | Responsibility |
|---|---:|---|
| Catalogue and EPUB content | 3 | Book metadata, original files and individual resources |
| Lending and reading | 3 | Loan history, expiry notices and bookmarks |
| ASP.NET Core Identity | 7 | Accounts, roles, claims, external logins and tokens |
| EF Core | 1 | Applied migrations in `__EFMigrationsHistory` |
| **Total** | **14** | |

## Reading the database diagrams

Each box represents a SQL table. The diagrams show keys and selected columns. **PK** means primary key, which identifies a row. **FK** means foreign key, which references another table. **PK, FK** means the column performs both functions. Multiple PK labels in one box form a single composite key.

Read the symbols at the far end of each line. Two bars mean exactly one. A circle and a bar mean zero or one. A circle and a three-pronged fork, called a crow’s foot, mean zero or many. The circle expresses optional participation. In these diagrams a solid line indicates that the parent key forms part of the child’s primary key. A dashed line indicates a separate reference. These are database conventions. The filled diamond in the [UML model](CurrentArchitecture.md) describes ownership.

## 1. Catalogue and EPUB storage

```mermaid
erDiagram
    Books ||--o| BookEpubs : stores
    Books ||--o{ BookResources : contains
    Books {
        uniqueidentifier Id PK
        nvarchar Title
        nvarchar Author
        nvarchar AuthorSortName
        nvarchar Edition
        nvarchar Publisher
        int PublicationYear
        datetimeoffset ArchivedAt
    }
    BookEpubs {
        uniqueidentifier BookId PK, FK
        varbinary EpubData
    }
    BookResources {
        uniqueidentifier BookId PK, FK
        nvarchar ResourcePath PK
        nvarchar ContentType
        varbinary Content
    }
```

**Why three tables?** A catalogue search needs the title and author. It can read those fields without loading a large binary file. The browser can then request just the images, stylesheets or XHTML documents it needs. Keeping the original EPUB also supports **Open full EPUB instead**. The trade-off is additional storage for the extracted resources.

- `BookEpubs.BookId` references `Books.Id` and is unique because it is the primary key.
- The resource key combines `BookId` and `ResourcePath`. Two books can both contain `images/cover.jpg`. The same book cannot have two entries with that exact path. The path uses `nvarchar(440)` with the case-sensitive binary collation `Latin1_General_100_BIN2`.
- Both binary columns use `varbinary(max)`. The registration service saves metadata, the original and the resources in one transaction. If a write fails, the transaction rolls back.
- A non-null `ArchivedAt` hides the book from the public catalogue. An active loan blocks archiving. Permanent deletion removes the archived edition and its dependent data, including its loan history.

## 2. Lending and reading

```mermaid
erDiagram
    AspNetUsers ||..o{ Loans : borrows
    Books ||..o{ Loans : appears_in
    Loans ||--o| ExpiryNotices : generates
    AspNetUsers ||--o{ ReadingBookmarks : saves
    Books ||--o{ ReadingBookmarks : identifies
    AspNetUsers {
        nvarchar Id PK
    }
    Books {
        uniqueidentifier Id PK
    }
    Loans {
        uniqueidentifier Id PK
        uniqueidentifier BookId FK
        nvarchar MemberId FK
        datetimeoffset BorrowedAt
        datetimeoffset DueAt
        datetimeoffset ReturnedAt
        datetimeoffset ExtendedAt
    }
    ExpiryNotices {
        uniqueidentifier LoanId PK, FK
        datetimeoffset ExpiredAt
        datetimeoffset EligibleAgainAt
    }
    ReadingBookmarks {
        nvarchar MemberId PK, FK
        uniqueidentifier BookId PK, FK
        nvarchar Location
    }
```

**Why does a loan have its own ID?** A member may borrow the same book several times. Each borrowing period needs its own dates and return status. A unique constraint on the member and book together would prevent legitimate repeat loans. The loan service checks for an existing active loan when borrowing. Separate indexes on `Loans.MemberId` and `Loans.BookId` support lookups.

**Why is a bookmark different?** Suppose Alex and Sam both borrow NASA’s *Earth*. Alex saves a photograph and Sam saves a paragraph. The two rows share a book ID and have different member IDs. Saving another passage updates only that member’s row. Returning the book ends access. A later loan has a different loan ID, but the same member and book still identify the saved place.

**Where are the rules enforced?** The primary key of `ExpiryNotices` limits each loan to one notice. The loan service calculates deadlines in UTC, allows one 30-day extension from the original due date and enforces a one-calendar-month wait after expiry for that member and title. An early return permits immediate reborrowing.

## 3. Identity and role membership

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : has
    AspNetRoles ||--o{ AspNetUserRoles : assigned_in
    AspNetUsers ||..o{ AspNetUserClaims : has
    AspNetRoles ||..o{ AspNetRoleClaims : has
    AspNetUsers ||..o{ AspNetUserLogins : links
    AspNetUsers ||--o{ AspNetUserTokens : owns
    AspNetUsers {
        nvarchar Id PK
        nvarchar Email
        nvarchar PasswordHash
    }
    AspNetRoles {
        nvarchar Id PK
        nvarchar Name
    }
    AspNetUserRoles {
        nvarchar UserId PK, FK
        nvarchar RoleId PK, FK
    }
    AspNetUserClaims {
        int Id PK
        nvarchar UserId FK
    }
    AspNetRoleClaims {
        int Id PK
        nvarchar RoleId FK
    }
    AspNetUserLogins {
        nvarchar LoginProvider PK
        nvarchar ProviderKey PK
        nvarchar UserId FK
    }
    AspNetUserTokens {
        nvarchar UserId PK, FK
        nvarchar LoginProvider PK
        nvarchar Name PK
    }
```

`AspNetUserRoles` implements a many-to-many relationship. One account can hold several roles, and each role can belong to many accounts. An account with both roles has two membership rows. The composite key prevents duplicate assignments. Identity supplies the claims, logins and tokens tables as part of its schema. Their presence alone does not enable external sign-in.

## Inspect the database

Run these read-only queries against the database selected for the API. The first lists the tables. The second checks publication storage without retrieving any book content.

```sql
SELECT TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_SCHEMA = 'dbo' AND TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_NAME;

SELECT b.Title, DATALENGTH(e.EpubData) AS EpubBytes,
       (SELECT COUNT(*) FROM dbo.BookResources AS r
        WHERE r.BookId = b.Id) AS ResourceCount
FROM dbo.Books AS b
LEFT JOIN dbo.BookEpubs AS e ON e.BookId = b.Id
ORDER BY b.Title;
```
