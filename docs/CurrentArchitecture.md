# How Shelf & Sound stores and reads an EPUB

[Return to setup and demonstration](../README.md)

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
