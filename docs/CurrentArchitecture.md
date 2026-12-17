# How Shelf & Sound stores and reads an EPUB

[Installation](../README.md) · [Database diagrams](DatabaseDesign.md) · [Authentication and roles](AccessControl.md)

## Registration

A librarian uploads an EPUB or supplies a direct Standard Ebooks link. The API checks the source, then `BookRegistrationService` selects an `IBookResourceExtractor`. The EPUB extractor preserves the original resource paths and bytes. `EpubReadingOrderValidator` checks the package manifest and reading order before the service starts its database transaction.

The transaction commits the catalogue record, original EPUB and extracted resources together. The original file supports the full-file fallback. The extracted resources allow a browser to request individual documents, images, fonts and stylesheets.

## Domain model

The diagram shows the main C# entities and their relationships. The Identity framework manages accounts and roles.

```mermaid
classDiagram
    Book "1" *-- "0..1" BookEpub
    Book "1" *-- "0..*" BookResource
    Book "1" -- "0..*" Loan
    IdentityUser "1" -- "0..*" Loan
    Loan "1" -- "0..1" ExpiryNotice
    Book "1" -- "0..*" ReadingBookmark
    IdentityUser "1" -- "0..*" ReadingBookmark
```

### How to read the domain diagram

**The diamond tells you who owns a part. The numbers tell you how many objects can be linked.** Follow one line at a time, especially where several lines meet the same box.

#### Boxes, diamonds and plain lines

| What you see | Meaning in this diagram |
|---|---|
| A rectangle with a name | A C# class. For example, each `Book` object represents one catalogue edition. A circled **C**, if shown, also means class. |
| Horizontal dividers inside a box | The top compartment names the class. The middle normally lists attributes or properties, and the bottom lists operations or methods. This overview leaves the lower compartments empty to focus on relationships. |
| A filled diamond ◆ at one end of a line | **Composition**. The diamond touches the whole. The other end points to a part owned by that whole. |
| Two filled diamonds side by side under `Book` | Follow the two lines separately. One connects `Book` to `BookEpub`, the original file. The other connects `Book` to `BookResource`, such as an image or stylesheet. Each diamond belongs to its own line. Their order on screen can vary. |
| A solid line with **no diamond** | **Association**. The model records a relationship without claiming whole–part ownership. For example, a loan links a member to a book. The book is a separate catalogue entry that other members can borrow. |
| A line without an arrowhead | The diagram leaves navigation direction unspecified. You can read the quantities from either end. |

**Does a plain line make a relationship optional?** No. Every `Loan` must reference exactly one `Book`, even though that line has no diamond. The `1` makes the book mandatory. A lower bound of `0` makes a relationship optional at that end.

**What happens on deletion?** Archiving preserves the EPUB and its resources. Permanent deletion removes both. A plain association can also involve deletion rules. For example, Shelf & Sound removes loan history when permanently deleting an edition. The application and database enforce these rules. The diagram alone cannot tell you which SQL operations run.

#### Numbers, dots and stars

The quantity printed beside each class is called its **multiplicity**. Pick one object at one end of a line, then read the label at the **opposite end** to find how many objects of that class can be linked to it.

| Label | Read it as | Example |
|---|---|---|
| `1` | Exactly one | Each loan belongs to one member. |
| `..` | From the lower bound through the upper bound | In `0..1`, the minimum is zero and the maximum is one. |
| `0..1` | Zero or one | A loan may have no expiry notice or one notice. A second notice for that loan is excluded. |
| `*` | Many, with no fixed upper bound. On its own it means `0..*`. | The star allows multiple resources. The actual count depends on the book. |
| `0..*` | Zero, one or many | A member can have no loans, one loan or several loans. |
| `1..*` | One or more | For comparison, this would require at least one related object. The current diagram uses `0..*` for resources. |

**Example from the catalogue.** NASA’s *Earth* was registered with one original EPUB and 270 resources. Follow the line from `Book` to `BookResource`. The `0..*` beside `BookResource` allows 270 resources. Follow the same line back from one photograph. The `1` beside `Book` says that this resource record belongs to exactly one edition. The diamond beside `Book` identifies the owner.

#### Every relationship in both directions

| Classes | Starting with one object on the left | Starting with one object on the right |
|---|---|---|
| `Book` and `BookEpub` | An edition can have zero or one original file. | Each file belongs to exactly one edition. |
| `Book` and `BookResource` | An edition can have zero or many resources. | Each resource belongs to exactly one edition. |
| `Book` and `Loan` | An edition can appear in zero or many loans over time. | Each loan refers to exactly one edition. |
| `IdentityUser` and `Loan` | An account can have zero or many loans. | Each loan has exactly one borrower. |
| `Loan` and `ExpiryNotice` | A loan can have zero or one expiry notice. | Each notice refers to exactly one loan. |
| `Book` and `ReadingBookmark` | An edition can have bookmarks from many members or none. | Each bookmark refers to exactly one edition. |
| `IdentityUser` and `ReadingBookmark` | An account can have bookmarks for many editions or none. | Each bookmark belongs to exactly one account. |

Two details come from the implementation. Successful EPUB registration always writes the original file, although the database relationship permits zero or one. The composite bookmark key `(MemberId, BookId)` allows just one saved place per member per edition. See the [database diagrams](DatabaseDesign.md) for the keys that enforce these limits.

### Entities and keys

| Entity | Key | Purpose |
|---|---|---|
| Book | Id | Stores bibliographic details and the archive date. |
| BookEpub | BookId | Preserves the uploaded publication. |
| BookResource | BookId, ResourcePath | Identifies a resource within a particular book. |
| Loan | Id | Records the member, book, borrowing time, due date, extension and return. |
| ExpiryNotice | LoanId | Records the deadline and the date the borrower becomes eligible again. |
| ReadingBookmark | MemberId, BookId | Keeps one location per member and book across separate loans. |

## Opening a book

1. **Read** loads the React reader bundle on demand. `ReaderEntry` supplies the reader factory through `ReaderProvider`.
2. The browser requests the EPUB container and package through the active loan. `BookReaderService` asks `ILoanService` to verify ownership and eligibility before requesting content from `IBookResourceStorage`.
3. The factory uses the publication layout to select a reflowable or fixed-layout session. The browser renders the original EPUB resources with epub.js.
4. **Save my place** sends a location to the API. Text uses an EPUB location identifier. For a photograph in a scrolling book, the reader can store the section, image index and relative position within the image.
5. The reader offers **Continue from saved place** when it finds a bookmark. A return or expiry blocks subsequent reading requests under that loan.

## How to verify

Open the browser’s Network panel before loading the catalogue. Reload with caching disabled, then select **Read**. The production build requests the ReaderEntry JavaScript bundle when the reader opens. Individual resource requests include the loan ID. To check persistence, save a passage, sign out, sign in with the same account and reopen the same active loan.
