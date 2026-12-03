# Shelf & Sound — UML class diagram

Members and librarians are roles assigned through ASP.NET Core Identity. Each loan records one member borrowing one title.

```mermaid
classDiagram
    direction TB
    class ApplicationUser
    class Book {
        +Title
        +Author
        +ArchivedAt
    }
    class Chapter {
        +Ordinal
        +Heading
        +Body
    }
    class Loan {
        +BorrowedAt
        +DueAt
        +ExtendedAt
        +ReturnedAt
    }
    class ExpiryNotice {
        +ExpiredAt
        +EligibleAgainAt
    }
    ApplicationUser "1" -- "0..*" Loan : holds as member
    Book "1" -- "0..*" Loan : loan history
    Book "1" *-- "1..*" Chapter : contains in order
    Loan "1" -- "0..1" ExpiryNotice : triggers on expiry
    ReadingService ..> LendingService : checks active loan
    ReadingService ..> Chapter : retrieves text
    LendingService ..> Loan : borrows, extends and returns
    LendingService ..> ExpiryNotice : records expiry
    CollectionService ..> Book : searches and maintains
```

The reader checks the signed-in member’s loan for the requested book before returning chapter text. Returning or reaching the due time ends access. Loan history stays available when a book is archived.
