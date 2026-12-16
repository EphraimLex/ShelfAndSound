# Shelf & Sound — E-book Lending Library

**Project design · 1–16 December 2026**  
**Student:** Ephraim Hakizimana  
**Delivery:** Individual full-stack prototype, three weeks

> **Current implementation — sections 12 and 13.** The browser selects one of two EPUB readers from the publication metadata. Sections 9–11 preserve earlier storage options and experiments. Use section 13 for the verified behaviour and open issues.

## 1. Purpose and scope

**Presentation scope.** EPUB is the only book format for the project presentation. The immediate priority is reliable opening and reading of borrowed EPUBs, including larger illustrated titles. PDF implementation will begin after the presentation.

Shelf & Sound lets visitors discover e-books, members borrow and read them in a browser, and librarians manage the collection. A member can save a passage, close the book and resume it later. The same published edition can serve several readers at once, each with a separate loan and reading position.

| Status on 16 December 2026 | Scope |
|---|---|
| Demonstrated | Public catalogue search, member accounts, EPUB import, borrowing, reading, bookmarks, returns, extensions, librarian loan monitoring blocking an archive attempt during an active loan, archiving, restoration and permanent deletion of a test title. Both EPUB layouts were demonstrated on desktop and in Chrome tablet simulation. |
| Integration or verification pending | Physical tablet checks, multi-book restoration, related-record cleanup after deletion and the intermittent resource timeout. |
| After the presentation | PDF reading and a format registry. Audiobooks, HTML and text-to-speech are possible later extensions. |

Sections 2–6 describe the roles, reader journey and application design. Section 7 covers verification. Sections 8–9 explain the format and storage changes, including what remains to be tested.

## 2. People and permissions

| Person | Permitted actions |
|---|---|
| Visitor | Browse the catalogue, search by title or author, browse by first letter, register or sign in. |
| Member | Borrow, view personal loans, read, save a passage, extend eligible loans and return individual titles. |
| Librarian | Register books, monitor all active loans, archive titles, restore selected books and permanently delete an archived title after confirmation. |

Public registration creates a Member account. Librarian privileges are assigned separately. The API checks roles and loan ownership independently of the React controls. Only librarians can see the list of borrowers. A librarian imports the published content intact. A revised publication is a new edition with its own book ID.

## 3. Member journey and lending rules

1. Search for a title or an author. A visitor can do this before creating an account.
2. Register or sign in as a member and choose **Borrow** beside the title.
3. Open **My Loans**, check the due date and choose **Read**.
4. Choose the saved passage or the beginning when a bookmark exists. Scroll, change the text size and use **Save my place** to record a new position.
5. Return to **My Loans**. Extend an eligible loan once or return the selected book. Other loans remain available.

**Each loan belongs to one member and one book.** A member may hold three or more different books. The first release has no overall borrowing cap. A member can have only one active loan for a particular title at a time. Different members can borrow the same title simultaneously. Each loan expires 30 days after borrowing unless extended. A member may extend an active loan once, at any time strictly before its original deadline. Add 30 days to the original due time, giving 60 days in total. At or after the applicable deadline the loan expires and cannot be extended. A timely return permits immediate reborrowing. Expiry starts the title-specific waiting period below. Every request for a file, bookmark or chapter requires an active loan owned by the signed-in member for that book.

**Example.** A member borrows A, B and C. Returning A removes it from My Loans and blocks subsequent chapter requests for A. B and C remain readable.

### Missed returns and borrowing the same title again

When an unreturned loan expires, remove the book from My Loans, end reading access, and retain the loan in SQL Server. Issue one expiry notice showing when the member can borrow that title again. The wait lasts one calendar month from the applicable due time (including any renewal). Use the same day and time the following month, or its last day if that day does not exist.

Apply the wait only to this member and title. Membership stays active, other titles remain available, and other members can borrow the same book. A timely return permits immediate reborrowing.

## 4. Screens and navigation

[Open the illustrated wireframe](https://chatgpt.com/library?file_id=libfile_a6855570e5208191bd9261db287a945c&account_id=personal)

The wireframe records the early design. The current workflow uses a shared catalogue with controls appropriate to the signed-in role.

| Area | Main interaction |
|---|---|
| Catalogue | Search by title or author, browse by first letter, show all books or clear the results. Members can borrow an available title. |
| Account | Register, sign in, reveal or hide a password, check the session and sign out. |
| My Loans | Show active titles, due dates, reading, extension and return actions. Show expiry notices even when no loans remain active. |
| EPUB reader | Display the original book with epub.js. Offer scrolling and text sizing for reflowable books, or page navigation and zoom for fixed layouts. Both support Save my place and Back to My Loans. |
| Register book | Supply title, author, optional sort name, edition and publication year. Choose one EPUB file or an approved direct Standard Ebooks link. Show the result beside the form. |
| View borrowed books | List the title, author, edition when present, borrower email, borrowing date and due date. Sort by earliest deadline. Allow refresh and hide. On narrow screens, use one card per loan. |
| Move to archive | Open a single librarian search panel. Choose title or author, select a book and confirm the move to the archive. Explain a refusal when a loan is active. |
| View archive | Under Archived books, choose Restore to catalogue for one or more titles. Delete permanently requires one selected title and explicit confirmation. |

### Catalogue and archive workflow

```mermaid
flowchart TD
    A[Library catalogue] -->|Archive when no loans are active| B[Archive]
    B -->|Restore one or more books| A
    B -->|Confirm permanent deletion| C[Permanently deleted]
```

**Removal is reversible.** The API sets `ArchivedAt` and hides the title from public results. Restoration clears that timestamp. Bulk restoration must reject a stale selection without partially restoring it.

**Permanent deletion is irreversible.** The API rechecks the archive timestamp and active loans. It erases the book record, original content, chapters, bookmarks, past loans and expiry notices. The final box represents the end of the record. There is no recoverable deleted-books list.

Check labels, keyboard navigation, visible focus, text resizing and tap targets. Test saved passages after rotating a tablet in both directions.

## 5. System design

Use React with JavaScript, Vite and Bootstrap for the frontend, a controller-based ASP.NET Core Web API on .NET 10 for application operations, ASP.NET Core Identity with cookie authentication for accounts, and EF Core with SQL Server for persistence.

| Responsibility | Design |
|---|---|
| Membership | Establish the authenticated user and role. |
| Collection | Supply the public catalogue and keep registration, archive, restoration and deletion restricted to librarians. |
| Lending | Prevent duplicate loans, apply deadlines, check ownership and provide the librarian’s active loan list. |
| Reading | Authorise the requested loan before serving protected files, bookmarks or chapters. |

### Request path

The Vite development server forwards `/api` calls to the ASP.NET Core API. The browser sends the loan ID. The server obtains the member ID from the authenticated session. It checks that the loan belongs to the member, is unreturned and has time remaining.

| Request | Responsibility |
|---|---|
| `GET /api/books` and `GET /api/books/search` | Return public catalogue metadata without file bytes. |
| `POST /api/books` and `DELETE /api/books/{id}` | Register a book or archive an eligible title. |
| `GET /api/librarian/loans` | Return active loans and borrower details. |
| `GET /api/librarian/removed-books` | List archived titles. |
| `POST /api/librarian/removed-books/restore` | Restore one or several selected entries. |
| `DELETE /api/librarian/removed-books/{id}?archivedAt=…` | Permanently delete the matching archived version. |
| `GET /api/me/loans` and `POST /api/me/loans` | List personal active loans or borrow a book. |
| `POST /api/me/loans/{loanId}/extend` or `/return` | Extend or return the member’s loan. |
| `GET /api/me/loans/{loanId}/resources/{path}` | Retrieve an individual publication resource for the loan. |
| `GET /api/me/loans/{loanId}/file` | Deliver the protected EPUB for the full-file fallback. |
| `GET` and `PUT /api/me/loans/{loanId}/bookmark` | Retrieve or save a member’s reading position. |
| `GET /api/me/loans/{loanId}/chapters` and `…/chapters/{number}` | Retrieve the chapter list or individual chapter text. |

The React reader requests the bookmark and opens the package through the protected resource endpoint. The complete EPUB is available as a fallback. A return or expiry blocks subsequent API access. Bytes already delivered to the browser cannot be recalled.

### Database relationships

```mermaid
erDiagram
    USER ||--o{ LOAN : holds
    BOOK ||--o{ LOAN : concerns
    BOOK ||--o{ BOOK_RESOURCE : supplies
    BOOK ||--o{ CHAPTER : contains
    BOOK ||--o| BOOK_EPUB : stores
    BOOK ||--o{ READING_BOOKMARK : identifies
    USER ||--o{ READING_BOOKMARK : saves
    LOAN ||--o| EXPIRY_NOTICE : triggers
```

#### How to read the diagram

ER stands for **entity–relationship**. Each box represents a kind of record, such as a book or a loan. Each line connects two kinds of records. To read a line, start at one box and look at the symbols beside the **other** box. For example, start at `BOOK` and follow *contains* to `CHAPTER`. The circle and fork beside `CHAPTER` allow zero or more stored chapter rows.

| Symbols beside a box | How many records? |
|---|---|
| Two bars | Exactly one |
| Circle and bar | Zero or one |
| Circle and fork (crow’s foot) | Zero or more |
| Bar and fork | One or more |

| Relationship | Read in one direction | Read in the other direction |
|---|---|---|
| User and loan | A user can have zero or more loans. A new member starts with zero. | Each loan belongs to exactly one user. |
| Book and loan | A book can appear in zero or more loans. | Each loan is for exactly one book. |
| Book and chapter | A book may contain several stored chapters. | Each chapter belongs to exactly one book. |
| Loan and expiry notice | A loan can trigger zero or one expiry notice. A timely return generates zero. | Each expiry notice refers to exactly one loan. |

**Why does a loan have its own box?** Imagine two members borrow *The Harbour*. The database stores one book record and two loan records. Each loan identifies the member and has its own due date. When one member returns the book, that loan ends and the other member can keep reading.

| Entity | Key data and constraints |
|---|---|
| User | Identity user ID and account details. Identity manages roles. |
| Expiry notice | Unique loan ID, expiry time and next eligible borrowing time. The loan identifies the member and title. |
| Book | Book ID, title, author, optional sort name, edition, seed key and archive time. |
| Book EPUB | Book ID is the primary key and a foreign key. EpubData stores the original bytes. A chapter-only title can lack an EPUB. |
| Reading bookmark | Member ID and book ID form the composite key. Location stores the passage identifier. A new loan of the same book can reuse the saved position. |
| Chapter | Chapter ID, book ID, chapter number, heading and text. Chapter number is unique within a book. |
| Loan | Loan ID, member ID, book ID, borrowed time, due time, optional extension timestamp and optional return timestamp. A loan is active only while unreturned and before its due time. |

Serialize borrowing decisions for the same member and title within a transaction, checking for an active loan and for an expired loan whose one-month waiting period is still in effect. Apply the single extension atomically. Store chapter text and loan history in SQL Server. Keep returned and expired loan rows when a member borrows again. Block title removal while any member holds an active loan.

## 6. Implementation decisions

**Expiry and history.** Show an expiry notice in My Loans even when the active list is empty. On dashboard access, reconcile expired loans and insert missing notices once per loan. Use UTC for decisions and display times in the member’s local time. Archive a title only when its active loans have ended. Coordinate archive and borrow in the same book-level transaction so both operations cannot succeed concurrently.

**Project organisation.** The React client lives in `shelf-and-sound-web/src`. The API uses Controllers, Services, Models and Data. EF Core migrations describe database changes. The development database is ShelfAndSoundDb on SQL Server Express.

**Dependency injection.** ReaderController obtains an ILoanService through constructor injection. LoanService checks the member and active loan. A scoped database context supports each request. TimeProvider supplies the clock for lending decisions. The new import and storage interfaces are described in sections 8 and 9.

**Content integrity.** Accept one EPUB source, enforce the import size limit, validate the package and extract chapters before committing the catalogue entry. Restrict downloads to approved HTTPS sources. Do not edit imported chapter text in the librarian interface.

**Future playback.** A proposed registry maps each format to a reader or player. An audio module could add a Listen action while reusing the loan check. Verify the design with a test handler before building the player.

[Revised task specification](https://chatgpt.com/space/page_4f77225a1e048191868445ac2d5dbd5b) · [Project folder guide](https://chatgpt.com/space/page_f9dc0d5bc6dc8191a80754d0efe11735)

## 7. Development and verification

| Week | Daily work | Demonstrable outcome |
|---|---|---|
| 1 — Design and setup | D1 settle lending rules and prioritise issues. D2 align wireframe and diagrams. D3 connect React, API and SQL Server. D4 implement registration and sign-in. D5 verify role-specific views and API permissions. | A member can sign in and a librarian can access collection management. |
| 2 — Lending and reading | D6 implement catalogue registration and search. D7 implement 30-day borrowing and due dates in My Loans. D8 build the chapter reader. D9 implement returns, one-time extensions and expiry-aware chapter access checks. D10 test the complete journey. | Borrow multiple titles, read chapters, and return one independently. |
| 3 — Test and present | D11 test role and loan rules. D12 review phone, tablet and desktop layouts. D13 resolve defects. D14 finish README, setup instructions and diagrams. D15 rehearse the presentation. | Reproducible GitHub project and a working 15–20 minute demonstration. |

### Acceptance checks

- Register a new member and verify the empty dashboard offers a way to borrow.
- Borrow A, B and C. All three appear in My Loans. Repeat Borrow for A and verify only one active loan exists for A.
- Have two members borrow A concurrently. Returning or extending one loan leaves the other member’s access and due date unchanged.
- At the due time, verify a fresh chapter request is denied and the expired loan remains in SQL Server. Reject reborrowing immediately before the eligibility time. At that time, allow borrowing and create a new loan record.
- Reject renewal at the exact deadline. A timely renewal moves the deadline to day 60 and produces no warning on day 30. A timely return produces no warning.
- While member A waits to borrow one title again, verify A can borrow another title and member B can borrow the restricted title. Verify a timely return allows immediate reborrowing.
- Extend an eligible loan once. Verify its new due date and confirm a second extension request cannot change it again.
- Open a book, move forward and back, and verify navigation at the first and last chapters.
- Return A. A new request to its chapter URL is denied. B and C still open.
- Verify that a visitor and a different member without their own loan cannot retrieve the chapter text.
- Verify librarian-only management. Block removal during a loan and confirm the member can still read.
- Reject an invalid EPUB and confirm the catalogue is unchanged. Check both file and approved link imports.
- Save and reopen a passage under the same member. Verify a second reader has an independent position.
- Return the final active loan, archive the title, confirm absence from search and restore it. Repeat with multiple archived titles.
- On a disposable record, verify direct permanent deletion is refused while the title is active. Archive it, cancel deletion once, then confirm and inspect all related records.

Track implementation in GitHub Projects. The final submission includes source code, a README with local setup and run instructions, database setup material as needed, the project plan and presentation. Demonstrate the EPUB journey from catalogue search to borrowing, reading, saving a passage, reopening and returning the book. Explain the observed whole-file timings and how to test the proposed reader. Identify any unresolved timeout explicitly. Mention PDF only as future work.

## 8. Extending Shelf & Sound to new formats — 14 December 2026

**Decision.** Program to an interface, not an implementation. A member borrows a title and selects **Read** in **My Loans**. The format determines how to open the content. The member’s identity, loan dates, return rules and archive protection apply across formats.

**Status.** EPUB is the working baseline. An initial backend refactoring is prepared for integration. PDF implementation is deferred until after the project presentation. Audio, HTML and other formats are possibilities. The earlier standalone PDF prototype is on hold. Its separate upload route and binary PDF/EPUB reader choice would require another change for every new format.

### 8.1 Where a new format fits

```mermaid
classDiagram
    BooksController --> IBookImportService : calls
    IBookImportService <|.. BookImportService
    BookImportService --> IBookFormatHandler : resolves by extension
    IBookFormatHandler <|.. EpubFormatHandler
    IBookFormatHandler <|.. PdfFormatHandler
    IBookFormatHandler <|.. AudioBookFormatHandler
    class IBookImportService {
        <<interface>>
        ImportAsync()
    }
    class IBookFormatHandler {
        <<interface>>
        Extension
        Stage()
    }
```

The dashed arrows point from a concrete class to the contract it implements. Solid arrows indicate dependencies. Only the EPUB format handler is supplied in Phase 1. The PDF and audio classes illustrate future registrations.

**Example.** A librarian uploads a file named InvalidBook.epub. The extension selects the EPUB handler. The handler inspects the ZIP container, package and reading order and tries to extract chapters. A renamed text file fails before any rows are staged. For a valid file the handler stages chapters. In the combined package the storage service handles the original bytes. The import service adds the catalogue entry and calls `SaveChangesAsync` once. The shared scoped EF Core context commits the related writes together.

### 8.2 Contracts and dependency injection

The initial sketch used separate `ValidateAsync` and `SaveAsync` methods. Phase 1 combines validation and preparation in `Stage` because both use the same in-memory bytes. A handler returns a user-facing error without staging changes, or stages valid content and returns null. Only the import service commits. Future readers and streaming services should have separate contracts.

These registrations apply to standalone Phase 1. In the combined storage package use `builder.Services.AddShelfBookStorage();` once instead. It includes both registrations.

```csharp
builder.Services.AddScoped<IBookFormatHandler, EpubFormatHandler>();
builder.Services.AddScoped<IBookImportService, BookImportService>();
```

The service receives `IEnumerable<IBookFormatHandler>` and builds a case-insensitive lookup. Each registration owns a unique extension. Unknown extensions are rejected. Duplicate registrations fail at service construction. File names guide selection, while the handler checks the actual bytes. Both uploads and approved EPUB downloads reach the same service.

| SOLID principle | Design consequence |
|---|---|
| Single responsibility | The controller handles HTTP, the handler interprets content, and the service coordinates the save. |
| Open/closed | Add and register a handler for a new format. Keep lending rules and the dispatch algorithm stable. |
| Liskov substitution | Every handler honours the same success, validation failure and cancellation rules. No handler commits early. |
| Interface segregation | Importing, authorising access, displaying pages and playing audio have different clients and contracts. |
| Dependency inversion | The import workflow depends on interfaces. Program.cs supplies the concrete implementations. |

### 8.3 Reader selection and bookmarks after the presentation

The planned API returns a stable format key for an authorised loan. React resolves that key through a reader registry, for example `epub → EpubReader` and later `pdf → PdfReader`. An unsupported key displays an explanation and a way back to **My Loans**. Every content request must verify the member, active loan and archive status on the server. Hiding a button provides no access control.

| Format | Reader controls | Saved location |
|---|---|---|
| EPUB today | Chapter navigation, scrolling, text size | Current passage using the existing location string |
| PDF after the presentation | Previous, next, page number, zoom, fit width | Page number, for example `pdf:12` |
| Audio considered | Play, pause, seek | Track and elapsed time |

Preserve existing member-and-book bookmark keys and legacy EPUB locations. Test an EPUB and PDF with the same reader and verify that another reader has an independent saved position.

### 8.4 Future database options for multiple formats

| Option | Benefit | Cost |
|---|---|---|
| Separate tables such as BookEpubs and BookPdfs | Clear format-specific constraints | More migrations and cleanup paths as formats grow |
| Shared BookContents with BookId, FormatKey, MediaType and content or storage reference | One lookup for format selection and a common lifecycle | Requires a migration plan for existing EPUBs and a decision about multiple versions per title |

Keep BookEpubs and Chapters during Phase 1. Before selecting shared storage, test a copy of the database, compare content hashes and row counts, verify existing IDs, loans and bookmarks, and test rollback. A book with several formats may need a separate content ID. Large audio files may need streaming storage.

Archiving hides the title and retains content. Restoration can return several titles together. Permanent deletion is available only from the archive after confirmation and an active-loan check. It must erase every stored representation, derived chapters, bookmarks, loans and expiry notices as agreed on Day 12.

### 8.5 Delivery sequence

**Before the presentation**

1. Prioritise repeatable EPUB opening. Compare whole-file and on-demand reading using section 10.5 when the prototype is ready. Keep the last verified configuration available for the demonstration.
2. Check EPUB upload, approved links, invalid file rejection, loan access, saved passages and the archive workflow. Use disposable titles for deletion tests.
3. Rehearse the EPUB demonstration. Use the architecture diagram to explain how interfaces allow future extensions. The presentation build requires no PDF packages, PDF tables or new reader registry.

**After the presentation**

1. Evaluate the multi-format storage options and introduce a reader registry. Preserve the existing EPUB controls, bookmarks and provider restrictions.
2. Add a PDF handler and reader. Test access, reading, saved pages, returns, expiry, archive, restoration and deletion for both formats.
3. Verify that registering a test handler requires no changes to loan rules or dispatch logic.

## 9. Deferred alternative — local EPUB storage

**Status on 16 December 2026.** The local storage package is on hold. Section 10 describes the current proposal. The instructions below apply only if we revisit this alternative. The 8 GB machine is the design constraint.

The reader requested one full file per opening and used epub.js for navigation. A 17.74 MiB EPUB took 2.881 seconds for one server read. Another attempt timed out at ExecuteReaderAsync. The earlier 2 ms query measured length only. The SQL wait snapshot did not identify which request belonged to the reader. These observations motivated an experiment, not a confirmed diagnosis.

### 9.1 Boundaries

Format handlers validate and prepare format-specific data. IBookStorage owns access to the original bytes. LoanService checks the member, active loan and archive status before handing the stream to ReaderController. A library member cannot request a physical path. SQL retains metadata, chapters, loans, bookmarks and recovery copies.

```mermaid
flowchart TD
    A[Member selects Read] --> B[Check active loan in SQL]
    B -->|Denied| C[Stop]
    B -->|Allowed| D[IBookStorage]
    D --> E[Verify private local copy]
    E -->|Valid| F[Stream to reader]
    E -->|Missing or damaged| G[Read SQL original]
    G --> F
```

MirroredBookStorage composes LocalFileStorage and DatabaseBookStorage. Registration uses dependency injection. Future cloud storage can implement the same contract. The handler and storage abstractions solve different problems. PDF support, a general format registry and streaming imports for large audio files remain separate work. The earlier reader loaded the entire EPUB into browser memory. Section 12 describes the replacement.

### 9.2 Lifecycle

The offline export computes a SQL SHA-256 digest and checks the temporary local file before publishing it. SQL originals remain available to undo the rollout. New imports write both stores. SQL changes commit together. The file system is outside the SQL transaction, so failures can require cleanup or re-export. Archive and restore change only availability. Permanent deletion from the archive removes both copies and the associated records. Recheck database recovery and authorisation before considering deletion of any recovery copies.

Record three time measurements per title using the README checklist. Compare the same loan and machine with local and database-only reads. If access time remains high, investigate SQL authorisation queries separately from file delivery.


### 9.3 Rollout and recovery if this alternative is revisited

1. Back up the development database and commit the project. Integrate the combined storage package, update the loan interface to return a stream and register services once.
2. Stop the running API. From the API project, build and run `dotnet run --no-launch-profile -- --check-storage`. Confirm the self-test passes before exporting.
3. Confirm the database and Windows account. Run `dotnet run --no-launch-profile -- --export-epubs`. Match every verified ID and byte count against BookEpubs. Include archived titles and keep SQL originals.
4. Start normally. Compare local and SQL reads for the same active loan. Record access time, stream-ready time and click-to-visible time separately. Repeat bookmark, access denial, archive and recovery tests.
5. For a read-path rollback, set `BookStorage:DatabaseReadsOnly` to `true` and restart. Writes and permanent deletion still affect both stores. A full rollback requires reverting the code and retaining the database originals.

Local files reside under the application account’s local data folder, outside the web root. Protect both files and checksums with operating-system permissions. The local reader verifies each file before streaming. This adds a disk pass. The SQL fallback still buffers an entire book. A successful export alone does not demonstrate that the timeout is resolved.


## 10. Proposed EPUB reading on demand — 15 December 2026

**Decision for the presentation.** Focus on opening an EPUB at the requested passage. Keep SQL Server and the original published file. Defer local file migration, PDF, audio and visual redesign. The design below has not yet been implemented or benchmarked.

### 10.1 What we observed

When a member selected **Read** for *Alice’s Adventures in Wonderland*, the earlier viewer requested the bookmark and the full 18,598,970-byte EPUB (17.74 MiB). One server retrieval took 2.881 seconds. A subsequent attempt timed out while executing the database command. The 2 ms size query read the length only. We have no confirmed root cause. The browser uses the loaded file for navigation, so changing chapters does not normally download the book again.

The existing chapter endpoints can already return individual stored texts. They provide a useful baseline for a text-only test. A faithful reading experience must also handle styling, images and links. The proposed change reduces what the reader needs before it can show the first passage.

### 10.2 Import once and preserve reading order

1. Validate the EPUB and retain its original bytes in `BookEpubs`. Read the package spine to establish the publisher’s reading order. A navigation heading may cover several documents, or several chapters may share one document.
2. Prefer chapter or section boundaries. For a long or unchaptered section, split at safe paragraph boundaries using a configurable size target. Keep a figure with its caption, preserve list and table structure, and allow oversized indivisible blocks. Generate balanced markup for each fragment.
3. Keep the original document path and source anchors. Map cross-references to their destination chunk and anchor. Store shared resources once per book, with paths resolved relative to their original document or stylesheet.
4. For existing titles, build the derived records alongside the current reader. Check reading order, resource links and saved positions before switching a title. Keep the original EPUB and existing chapter records available for rollback.

**Why not pages 1–30?** The same passage may appear on page 12 on a laptop and page 19 on a tablet. These illustrative numbers change with font size and screen width. The source paragraph stays the same.

### 10.3 Proposed relational model

Use one shared `BookChunks` table. Each imported title adds rows. The pair `(BookId, ChunkNumber)` identifies a reading unit, so different books can each have a chunk 1.

```mermaid
erDiagram
    BOOK ||--o| BOOK_EPUB : retains
    BOOK ||--o{ BOOK_CHUNK : contains
    BOOK ||--o{ BOOK_RESOURCE : includes
    BOOK ||--o{ READING_BOOKMARK : has
    USER ||--o{ READING_BOOKMARK : saves
    BOOK_CHUNK |o--o{ READING_BOOKMARK : locates
```

| Table | Keys and content | Purpose |
|---|---|---|
| Books | Existing BookId represented by Books.Id | Keep catalogue identity, availability and loans stable. |
| BookEpubs | BookId, EpubData | Retain the original for reprocessing and rollback. |
| BookChunks | Composite primary key (BookId, ChunkNumber), Title, Content, SourcePath | Retrieve one ordered, sanitised XHTML fragment. Allow a missing title for unchaptered content. |
| BookResources | Unique (BookId, ResourcePath), ContentType, Data | Supply an illustration, font or stylesheet when needed. Use a resource ID and indexed path digest if long paths exceed SQL Server index limits. |
| ReadingBookmarks | Existing primary key (MemberId, BookId), Location, nullable ChunkNumber | Keep each member’s saved location. When present, the chunk reference must belong to the same book. |

For example, the illustrative keys (A, 1), (A, 2) and (B, 1) represent three rows in one table. A reader resuming at (A, 2) can request that row directly. A chunk can reference several resources, and different chunks can reuse the same resource.

Preserve each existing epub.js location string. Resolve its original source position to a chunk and an anchor before writing the optional chunk number. Never assume that the same epub.js identifier applies unchanged to a split document. If mapping fails, offer the original reader and preserve the bookmark. Rebuild mappings if the chunking algorithm changes.

### 10.4 Interfaces and request flow

| Contract | Responsibility |
|---|---|
| IBookChunker | Convert validated content into ordered fragments, resource references and source positions. EpubChunker is the first proposed implementation. |
| IBookStorage | Provide the chunk and resource operations required by this design. The deferred package has a whole-file contract. Keep those operations separate through a narrow chunk repository if both versions coexist. |
| IBookReaderService | Check the member’s loan, resolve the requested position and request only the necessary data through the storage abstraction. |

**Program to an interface.** Inject the storage contract into the reader service. A test implementation can record which chunks the reader requests. **Open/Closed Principle.** A future format can provide a new handler, chunking strategy and reader registration. Loan ownership, return, extension and expiry rules stay in the lending service. Initial refactoring and registration are expected.

```mermaid
flowchart TD
    A[Member selects Read] --> B{Active loan owned by member?}
    B -->|No| C[Deny access]
    B -->|Yes| D{Mapped bookmark?}
    D -->|Yes| E[Fetch saved chunk]
    D -->|First visit| F[Fetch first chunk]
    D -->|Unmapped legacy location| G[Offer original reader]
    E --> H[Render passage and required resources]
    F --> H
    H --> I[Check loan again on next request]
```

For each chunk, image, stylesheet and bookmark request, derive BookId from the authenticated member’s active loan. Reject expired, returned, archived or unrelated access. Restrict resource paths to the same book, isolate untrusted markup, disable scripts and prevent external requests. Render the current chunk first. Near its end, optionally fetch the next chunk and release distant chunks to limit memory use.

Archiving retains all derived records. Restoration makes them available again. Permanent deletion must remove chunks and resources together with bookmarks and the original data under the existing archive-only rules.

### 10.5 How to verify the proposal

- Compare the original reader, the existing chapter-text option and the proposed reader on the same machine and loan. Record cold and repeat runs separately. Measure click to visible passage, transferred bytes, API duration and failures. Only compare timings with the same start and end points.
- On first opening, confirm that no whole-file request occurs and that the first chunk appears before optional prefetch. Resume from a middle chunk without requesting every earlier chunk.
- Test a book without chapter headings, an illustrated book, internal links, a font change and tablet rotation. Check for skipped or duplicated paragraphs, missing images and incorrect bookmarks.
- Verify that another member cannot access a borrower’s resources. Return or expire the loan and repeat the request. Test archive, restore and permanent deletion on a disposable title.
- **Presentation evidence.** Report the measured whole-file result and the observed timeout. Claim an improvement only after collecting comparable results. If the prototype is incomplete, show the design and identify the remaining tests.

### 10.6 Library-wide reading requirement

**Every current and future catalogue title must use the same reading workflow.** The active loan identifies the book. Its stored reading order and the member’s bookmark determine the starting section. Never select a starting chapter by title, hard-coded ID or an assumed number of introductory sections.

| Title in the development database | Stored text sections | Largest section (KiB) |
|---|---:|---:|
| Alice’s Adventures in Wonderland | 18 | 27.09 |
| The Harbour | 2 | 0.37 |
| The Time Machine | 17 | 69.85 |

The 15 December database query returned 37 text rows. These include front matter and end matter. The first numbered chapter occurs at row 4 within Alice and row 2 within The Time Machine. The Harbour has stored chapters without an original EPUB in the earlier file inventory. This makes it a useful test of whether reading depends on downloading an original file.

Start by testing the existing chapter API for all three titles. It retrieves each section using the loan and chapter number. For future imports, test a single long document without headings and split oversized text at safe boundaries. Confirm that books with no usable text sections have an explicit alternative or a clear import error. An inner join omits books with zero chapter rows, so check catalogue coverage with a left join. Text row sizes exclude images and styling and do not measure reading speed.

## 11. Earlier experiment — Deliver original EPUB resources on demand

**Decision under evaluation.** Preserve each publication as supplied. Start with the publisher’s existing XHTML documents and the resources they reference. A reflowable book has no stable group of 20 display pages across screen sizes. A single very large XHTML document may still require further work. Keep the original EPUB and existing bookmark data throughout the experiment.

### First test, before a migration

1. Confirm which EpubReader.jsx and epub.js version are running. Use an isolated, trusted development fixture with the original EPUB paths intact. Keep library files outside public static folders.
2. Open the unpacked publication using directory mode. Record the initial requests and bytes before the first readable passage. Check that the full /file download is absent. Navigate to a later section and observe additional requests.
3. Check images, fonts, styling, internal links, changing font size and reopening a saved passage. Compare with the original viewer. Repeat with a second publication of different structure. A chapter-only sample cannot test EPUB fidelity.
4. Proceed only after checking the evidence. If directory mode fetches too much, investigate a custom resource loader or Foliate-js before developing a custom renderer.

### If the test succeeds

Consider one shared BookResources table with BookId, ResourcePath, ContentType and Data. Preserve exact internal paths and enforce uniqueness per book. Retain BookEpubs as the original and Chapters for existing features. Use IBookResourceStorage for lookup and a loan-scoped API such as GET /api/me/loans/{loanId}/resources/{**path}. Derive the book from the authenticated member’s active loan on each request. Reject traversal and cross-book access. Isolate publication content, keep scripts disabled and prevent untrusted external loads. Verify denial after return or expiry.

This is a candidate design. No performance gain, bookmark compatibility or complete rendering fidelity has been demonstrated. Present the timeout as an observation and the new approach as a hypothesis until tested.

## 12. Reader interface and dependency injection — 16 December 2026

**Decision.** A publication supplies content, spine order and layout metadata. A reader strategy implements the reading contract. React owns the toolbar and reading session. ASP.NET Core continues to resolve server services through its existing DI container and constructor injection. Rendering runs in the browser, so no C# rendering services are registered.

The React composition root provides a factory through context. It injects the EPUB engine and an ordered registry of strategies. Each open book receives its own reader instance. The factory uses package metadata to select a strategy. Reflowable books use continuous scrolling and font size controls. Fixed layouts use paginated navigation and proportional zoom. The shared session handles authorization failures, bookmark requests, cleanup and the explicit full-file fallback. Store EPUB CFIs, never a screen number, as bookmarks. Future PDF work requires a PDF loader and reader registration, plus API support.


### Responsibilities and lifetime

| Component | Responsibility |
|---|---|
| `main.jsx` and `ReaderProvider.jsx` | Wrap the React application in a provider. Supply a default factory or inject a substitute for testing. |
| `publicationReaders.js` | Register the fixed-layout and reflowable strategies. Select by package layout, defaulting to reflowable when absent. Create an independent session for each open publication. |
| `EpubReader.jsx` | Open the loan, offer a saved position, select the appropriate controls, save the current location and release the session when the reader closes. |
| `reader.css` | Arrange the toolbar and reading viewport. Keep navigation, zoom and saving accessible on narrower screens. |
| ASP.NET Core | Resolve loan and storage services through constructor injection. Check access, serve original resources and persist bookmarks. |

The browser contract is a JavaScript object documented with JSDoc. The factory exposes `createBook` and `createReader`. The session exposes `fixed`, `display`, `move`, `setSize`, `bookmark` and `close`. The publication supplies data. The strategies supply behaviour.

### Opening and resuming a loan

1. Request the bookmark for the signed-in member’s loan. A first reading can have no saved location.
2. Resolve the package path from `META-INF/container.xml`. Open the OPF with epub.js and retrieve resources as needed. The reader offers a full-file fallback when the initial resource route fails.
3. For reflowable content, scroll continuously and adjust text size from 75% to 200%. For fixed layout, use Previous and Next and scale the whole page or spread from 100% to 300%. Select the displayed percentage to reset to 100%.
4. Save an EPUB Canonical Fragment Identifier (CFI) through the bookmark endpoint. For a spread, save its starting location. The browser stores fixed-layout zoom per loan. Another device can retrieve the passage without inheriting that zoom. Reflowable text size is a separate browser preference.
5. On exit, release the book and its resize observer. The My Loans view skips requests when React has already cleaned up the corresponding effect.

## 13. Tablet layout and verification — 16 December 2026

At tablet widths the toolbar can use two rows. The title shortens with an ellipsis when space is limited. The controls have a minimum target size of 44 × 44 CSS pixels. For fixed-layout books that allow spreads, epub.js uses available width with a configured 900-pixel spread threshold. The 70-entry Hubble counter follows the spine. It counts reading-order entries, which can differ from printed page numbers.

**Portrait correction.** On a single portrait page, the reader measures spare width inside the frame and shifts the rendered page to leave half on either side. It clips artwork that would extend into the margins. Rotation clears the adjustment before recalculation. The stored EPUB stays unchanged.

| Chrome iPad Mini simulation | Observed result |
|---|---|
| Hubble at 100% | [Portrait entry 42](screenshots/hubble-portrait.webp) has even margins after correction. The [landscape spread](screenshots/hubble-landscape.webp) shows 42–43 together. |
| Hubble at 175% | Rotation retained entry 42 and the displayed zoom. The enlarged spread extends beyond the viewport. |
| The Time Machine at 100% | [Portrait](screenshots/time-machine-portrait.webp) and [landscape](screenshots/time-machine-landscape.webp) show text wrapping to the available width with the toolbar visible. |

![Centred Hubble page 42 in simulated portrait mode](screenshots/hubble-portrait.webp)

![Hubble spread 42–43 in simulated landscape mode](screenshots/hubble-landscape.webp)

**Limits.** The final margin correction was visually confirmed in portrait. Repeat the landscape check with that build. Confirm touch panning, bookmark recovery after rotation and controls on a physical tablet. Desktop testing reached entry 70, but backward navigation also triggered a SQL timeout. A later successful run does not establish a fix. Capture the resource path, request duration and matching API and database activity if it recurs.
