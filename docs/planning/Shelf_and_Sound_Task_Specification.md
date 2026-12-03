# Shelf & Sound — Implementation task specification

**Owner:** Ephraim Hakizimana · **Release:** three-week individual full-stack prototype · **Date:** 1 December 2026

## 1. Assignment and scope

Build a locally runnable e-book lending library. A visitor registers, a member borrows several titles and reads them in a browser, and a librarian maintains the books and their chapters. The demonstration must show a real database-backed reader. Use this specification for behaviour where the earlier wireframe shows a simplified journey.

Deliver a React/JavaScript frontend using Vite and Bootstrap, a controller-based ASP.NET Core Web API, ASP.NET Core Identity with cookie authentication, EF Core migrations, and SQL Server. Use .NET 10 for a new solution. Keep one backend application with distinct collection, lending and reading responsibilities. Public catalogue browsing, book previews, audio playback, text-to-speech, EPUB/PDF import, payments and cloud deployment are outside this release.

**Teacher-confirmed release scope.** Demonstrate borrowing an e-book and reading its chapters directly in the browser. Audiobook playback belongs to a later release. The reader calls the lending service for access decisions so a future player can reuse that decision.

**Prototype defaults selected to complete the design:** deliver expiry notices in My Loans and archive removed books in SQL Server. Use UTC for deadline arithmetic, show local dates and times to readers, and provide plain-text sample chapters. API routes below are a proposed contract for this implementation.

## 2. Roles and user interface

| Screen | Access | Required behaviour |
|---|---|---|
| Home | Public | Explain lending. Offer Become a member and Sign in. |
| Register / Sign in | Public | Label email and password fields. Display field errors. Successful registration creates a Member and leads to sign-in. Successful sign-in opens the appropriate dashboard. |
| My Loans | Member | Show personal active books, due times, Read, Return and eligible Extend controls. Include Borrow a book and expiry notices even when the active list is empty. |
| Borrow a book | Member | List current titles and authors. Filter by case-insensitive title or author substring. For each title show Borrow, Already borrowed, or the next eligible date. Include a no-results state. |
| Borrow confirmation | Member | Name the borrowed book. Offer Read, Borrow another book and My Loans. Each borrow action selects one title. |
| Reader | Member with active loan | Open chapter 1. Show title, chapter heading and text. Offer previous/next where available and Back to My Loans. On loss of access clear displayed content when the request fails and link to My Loans. |
| Return confirmation | Member | Name the selected title. Cancel preserves the loan. Confirm refreshes My Loans. |
| Manage titles / editor | Librarian | List, add and edit titles, authors and ordered chapters. Confirm removal by title. Explain an active-loan conflict and preserve the book. |

Provide consistent role-specific navigation, sign-out, a shared footer, keyboard-operable controls and visible focus. Use one readable text column in the reader. Test at phone and desktop widths. Handle pending requests, empty results, validation and retryable failures. Reloading a protected route must restore session state before selecting a dashboard.

## 3. Lending rules and time boundaries

Obtain the current UTC instant from an injectable server clock. Read it at the point a lending decision takes effect. Treat deadlines as exclusive.

| Operation | Preconditions and outcome |
|---|---|
| Borrow | Title exists and is available for lending. Member has no active loan or unexpired waiting period for this title. Insert a fresh loan with due time equal to borrowing time plus 30 days. |
| Hold several books | Enforce no overall borrowing cap in this release. Different members may hold the same title simultaneously. Each member can hold only one active loan per title. |
| Read | Require an unreturned loan for this member and book, with current time strictly before its due time. Verify chapter membership on every chapter request. |
| Extend | Owner only, once, while active. Set due time to original due time plus 30 days (60 days from borrowing), record extension time, and show revised due time. |
| Return | Owner only, strictly before due time. Record return time, remove the title from active loans, stop subsequent reading access, and permit immediate reborrowing. |
| Expire | At the due instant an unreturned loan ceases to be active. A late Return or Extend cannot reverse expiry. Preserve the row and issue one expiry notice. |
| Borrow after expiry | For this member and title only, allow a new loan when current time is at least due time plus one calendar month. Clamp to the last day of a shorter month and retain UTC time of day. Other borrowing and membership continue normally. |

**Worked example.** Borrow A on 1 January 2027 at 12:00 UTC. Its original deadline is 31 January at 12:00. Without renewal, access ends then and reborrowing first becomes possible on 28 February at 12:00. If renewed before the January deadline, its new deadline is 2 March at 12:00. Expiry then permits reborrowing on 2 April at 12:00. B and C held by the same member are independent.

## 4. Persistence and consistency

| SQL Server entity | Required fields and invariants |
|---|---|
| Identity user and roles | Unique normalized email, Identity-managed credentials, Member or Librarian role. Public registration cannot assign Librarian. |
| Book | ID, title, author, optional archive timestamp. Keep archived rows referenced by history. |
| Chapter | ID, book foreign key, positive ordinal, heading and plain-text body. Unique book/ordinal pair. Save chapter order and contents together. |
| Loan | ID, member and book foreign keys, borrowed time, due time, optional extension time and return time. Index member/book for eligibility and book/due time for active-loan checks. |
| Expiry notice | Unique loan foreign key, expiry timestamp and eligible-again timestamp. Derive recipient from loan. Keep notices across sign-outs and application restarts. |

Use foreign keys and EF migrations. Validate trimmed title, author, headings and nonempty bodies. Require at least one chapter and consecutive ordinals starting at one on create/update. Serve chapter text as text. Seed at least three readable titles including one with multiple chapters, using original sample content. Seed roles idempotently and document a development-only way to provision a librarian without committing a password.

**Concurrency:** coordinate borrow and archive on the same book inside a SQL transaction, for example by acquiring an update lock on the book row before testing eligibility or active loans. Use conditional, transactional updates for return and extension. Recheck affected rows after conflicts. Concurrent borrows by one member must produce exactly one active loan. A clock-dependent active state cannot be enforced by uniqueness on unreturned rows alone because expired rows are retained.

**Expiry processing:** compute eligibility from persisted times on every relevant request so correctness survives downtime. On dashboard access, reconcile the member’s unreturned, expired loans and insert missing notices idempotently before listing notices. The unique loan key prevents duplicates on retries. Show the book title, expiry and next eligible date even when the member has zero active loans.

## 5. HTTP contract

Use JSON under /api and ISO 8601 timestamps with offsets. All IDs are server-issued. Member endpoints obtain identity from the authenticated session. Use request/response DTOs. Apply antiforgery protection to cookie-authenticated mutations and document the token exchange for the React client.

| Method and path (under /api) | Input and successful result |
|---|---|
| POST /auth/register | Email and password → 201; Member created. |
| POST /auth/login | Email and password → 200; set session cookie, return role. |
| GET /auth/me · POST /auth/logout | Current user and role → 200; logout clears cookie → 204. |
| GET /books?q= | Member metadata list → 200; each row includes bookId, title, author, borrowing state and eligibleAgainAt when applicable. |
| GET /me/loans | 200; active loans with loanId, bookId, title, author, dueAt and canExtend. |
| GET /me/notices | 200; reconciled expiry notices for this member, newest first. |
| POST /me/loans | Body containing bookId → 201 with new loan summary. |
| POST /me/loans/{loanId}/extend | 200 with revised loan summary. |
| POST /me/loans/{loanId}/return | 204 on timely return. |
| GET /books/{bookId}/chapters/{ordinal} | 200 with book title, ordinal, heading, body, previous and next ordinals (null at boundaries). |
| GET /admin/books · GET /admin/books/{id} | Librarian list or full editable title with chapters → 200. |
| POST /admin/books · PUT /admin/books/{id} | Body with title, author and ordered chapters → 201 on create or 200 on update. Validate the entire change before committing. |
| DELETE /admin/books/{id} | 204 after archive; block if any member holds an active loan. |

Return 400 for invalid input, 401 for missing authentication or invalid credentials, 403 for wrong role or missing reading entitlement, 404 for unknown resources or another member’s loan ID, and 409 for conflicting lending or archive operations. Return stable machine-readable error codes and a readable message. Include eligibleAgainAt on a waiting-period conflict. Catalogue and loan-list responses must omit chapter bodies. Keep protected responses out of shared caches.

## 6. Implementation tasks and completion evidence

| Task | Depends on | Work and evidence |
|---|---|---|
| T1 · Foundation | — | Establish frontend, API, database configuration, migrations and seed data. From a clean checkout, start both services and retrieve a seeded title through the application. |
| T2 · Accounts | T1 | Implement register, sign-in, session restoration, role guards and logout. Demonstrate both dashboards and direct API role checks. |
| T3 · Collection | T2 | Implement librarian title/chapter editing, archive and member search. Verify failed edits preserve prior content. Complete archive/loan race test with T4. |
| T4 · Lending | T2, T3 | Implement time rules, concurrency, notices and history. Use a controllable clock for tests. Verify SQL Server behaviour for transactions and concurrent requests. |
| T5 · Member experience | T3, T4 | Connect dashboards, borrowing, reader, renewal and return through real endpoints. Verify refresh, direct links, empty states and expired access. |
| T6 · Delivery | T1–T5 | Run acceptance suite, review responsive layouts, document local setup and rehearse a 15–20 minute demonstration. |

Suggested schedule: week 1 foundation, accounts and a database-backed title; week 2 collection and the complete lending/reading journey; week 3 boundary tests, UI review, documentation and rehearsal. Track tasks and acceptance evidence on the existing GitHub project board.

## 7. Acceptance suite

Use service tests for time calculations, SQL Server integration tests for persistence and concurrency, and browser checks for the principal journeys.

1. Register, sign in, see empty My Loans, refresh, then sign out. Verify protected API access now requires sign-in.
2. Borrow A, B and C. Return A and open fresh chapter requests for all three. Only B and C succeed. Borrow A again and verify a distinct history row.
3. Two members borrow A concurrently and both succeed. Two simultaneous borrow requests by the same member create one loan and one conflict.
4. Renew just before the original deadline. Verify exactly 60 days total, no notice at day 30 and rejection of a second renewal, including simultaneous renewal attempts.
5. On an unrenewed loan at its exact deadline, verify Read, Return and Extend are denied. Repeat after renewal at day 60.
6. Run the January example in section 3. Test one instant before and exactly at eligibility. Another member can borrow A throughout and the restricted member can borrow B.
7. Restart after expiry. Open My Loans twice. The book stays absent, its history persists and exactly one notice shows the eligible date.
8. Try to operate on another member’s loan and read an unborrowed book via a direct chapter URL. Verify no private loan details or chapter body are returned.
9. Create a multi-chapter title, edit its order, borrow it and read the first and last chapters. Verify only applicable navigation appears and the displayed text matches SQL Server.
10. Attempt archive while any member holds the book. After all loans end, archive it. Verify catalogue exclusion, preserved history, and consistent results when archive competes with borrow.
11. Filter by mixed-case author or title, clear an empty search, cancel a return and retry a failed operation. Verify dashboard contents remain correct.
12. On phone and desktop, complete sign-in → borrow → read → renew → return. Check keyboard navigation, focus, form labels and legibility.

## 8. Definition of done

Deliver source code on GitHub, EF Core migrations, setup/seed instructions, automated tests and recorded manual checks. README must cover prerequisites, configuration keys, database setup, starting both applications, librarian provisioning, test commands, architecture and links to planning material. Demonstrate the full borrower journey and librarian access. Report test results and outstanding limitations accurately. Keep future media support possible by reusing the loan entitlement check independently of chapter rendering.

## 9. Implementation handoff

The following engineering defaults resolve choices left open in the design. Keep the public behaviour and tests consistent if the existing repository uses different folder names.

### 9.1 Application boundaries

| Component | Owns | Calls |
|---|---|---|
| React screens | Forms, navigation, loading and error states | One API client that handles JSON, cookies and antiforgery headers |
| API controllers | Binding, role checks, validation responses and HTTP status | Account, catalogue, lending or reading service through constructor injection |
| Lending service | Borrow, extend, return, notice reconciliation and access decisions | EF Core context and injected TimeProvider |
| Reading service | Resolve a requested chapter after checking entitlement | Lending entitlement query and chapter projection |
| Collection service | Catalogue search, ordered chapter writes and archive decisions | EF Core context and shared active-loan predicate |
| SQL Server | Identity records, books, chapters, loan history and expiry notices | EF Core migrations applied before startup |

Keep transaction ownership in the service performing the operation. Read entitlement and chapter contents in one database query or a consistent transaction. Centralize the expression for an active loan so the reader, dashboard and archive checks agree.

### 9.2 Data conventions

Use GUIDs for book, chapter and loan IDs. Store UTC times as datetimeoffset(7). Use nvarchar(200) for title, author and chapter heading and nvarchar(max) for body. Reject blank fields and overlong values with field errors. Preserve paragraph breaks in the body. Map timestamps to DateTimeOffset in C#. Use AddDays(30) for loan duration and AddMonths(1) on the UTC due time for the waiting period. A returned historical row never starts a waiting period.

Replace a book’s ordered chapter collection atomically on edit. The editor sends the entire ordered array, and the server assigns ordinals by array position. Replace old rows and insert new rows within the same transaction so swapping two chapters cannot violate unique ordinals. Member URLs use book ID and ordinal. Refreshing a chapter after an edit displays the current edition. Show only unarchived books in the management list. Reject updates to archived books.

### 9.3 Wire formats and failure handling

Use camelCase JSON. Lists are JSON arrays. The following field lists are normative. A question mark denotes a nullable value.

| DTO | Fields |
|---|---|
| Session | userId, email, role (Member or Librarian) |
| Account credentials | email, password |
| Catalogue item | bookId, title, author, borrowingState (available, active or waiting), eligibleAgainAt? |
| Loan summary | loanId, bookId, title, author, borrowedAt, dueAt, canExtend |
| Notice | loanId, bookId, title, expiredAt, eligibleAgainAt |
| Chapter response | bookId, bookTitle, ordinal, heading, body, previousOrdinal?, nextOrdinal? |
| Book editor input | title, author, chapters (array of objects with heading and body) |
| Admin list item / editor response | List item has bookId, title and author. Detail, create and update responses also include the ordered chapters array. |
| Error | code, message, optional errors (object mapping input fields to arrays of messages), optional eligibleAgainAt |

Register returns an empty 201 response. Login and session lookup return Session. GET /api/auth/csrf returns an antiforgery cookie and a JSON object with requestToken. Fetch this before form POSTs, send the token as X-CSRF-TOKEN for mutations, and refetch after a change of identity. Proxy /api from the development frontend to the API so browser requests use the same origin. On sign-out discard cached member data.

| Scenario | HTTP status and code |
|---|---|
| Invalid fields, rejected antiforgery token | 400 validation_failed or csrf_invalid |
| Missing session, incorrect sign-in details | 401 authentication_required or invalid_credentials |
| Wrong role, no active loan for chapter | 403 role_forbidden or reading_access_denied |
| Unknown book/chapter, archived title requested for borrowing, unknown or unowned loan | 404 resource_not_found |
| Active duplicate, title waiting period | 409 already_borrowed or waiting_period |
| Return/renew on ended loan, repeat renewal on active loan | 409 loan_ended or already_extended |
| Archive with outstanding active loans, duplicate registration email | 409 active_loans_exist or email_in_use |

Check session and role before looking up private resources. For a known book, check entitlement before revealing whether a chapter exists. For a loan mutation, check ownership, then active status, then renewal eligibility. Sort catalogue by title, author and ID, active loans by ascending due time and ID. Provide stable ordering when timestamps tie.

### 9.4 Member navigation and recovery

Use /, /register and /login for public screens, /my-loans and /borrow for member screens, /read/{bookId}/{ordinal} for chapter links and /admin/books for management. Confirmation may use a dialog or a separate view. Borrow confirmation appears only after the server commits the loan. After a successful extension replace the displayed due time and remove Extend. On timely return remove just the returned loan.

On startup fetch the session before rendering protected pages. A signed-out direct link opens sign-in. After sign-in, resume the requested local path if permitted. On a forbidden chapter response, clear prior chapter text and show a link back to My Loans. Disable submit while a mutation is pending. When a network failure leaves the result unknown, reload authoritative loan or catalogue state before offering a retry. Return Cancel closes the confirmation without an API mutation.

### 9.5 Development sequence and verification

1. **Bootstrap.** Create the .NET solution and React client. Configure SQL Server with ConnectionStrings__LibraryDb. Commit migrations and dependency lockfiles. Make seed execution repeatable. Verify a clean database receives the sample books exactly once, including after a second startup.
2. **Identity.** Build member registration, role provisioning, session, antiforgery and sign-out. Verify session restoration after refresh and a direct member request to each librarian operation. Provide a development-only librarian provisioning command or startup option with credentials supplied by the operator.
3. **First readable book.** Implement catalogue query, borrow, active loans and chapter access. Connect a single path from sign-in to reading chapter two. Verify that copying the chapter URL into another member’s session denies access.
4. **Full loan lifecycle.** Implement independent returns, one renewal, expiry, notice reconciliation and waiting-period eligibility. For each boundary rule, write a failing service test using a fixed clock, implement the rule and rerun. Run competing operations using separate database contexts against SQL Server. Assert persisted state as well as both HTTP outcomes.
5. **Librarian workflow.** Build create/edit/archive screens. Verify chapter reordering, rejected blank chapters and archive contention. An invalid edit must preserve the previous chapter order and bodies. If archive wins a race against borrow, borrowing fails. If borrow wins, archive returns a conflict.
6. **Delivery rehearsal.** From a clean checkout follow only README instructions. Run backend tests, frontend build and browser checks. Use two member accounts for privacy checks. Record commands, pass/fail results and any unresolved issues. Demonstrate a librarian adding a title, then a member borrowing it, navigating its chapters, renewing and returning it. Demonstrate expiry through a controlled test clock.

### 9.6 Agent completion checklist

- [ ] Every section 5 endpoint is implemented and reachable from the appropriate screen or client operation.
- [ ] All twelve section 7 scenarios have reproducible evidence, with SQL Server used for constraints, persistence and concurrent writes.
- [ ] A reader with one active loan cannot fetch text for another title by changing the URL. No chapter bodies appear in catalogue responses or public assets.
- [ ] Application restart preserves loan history, notices and chapter contents.
- [ ] README names the exact install, migrate, seed, start, build and test commands used, including configuration for the client and API.
- [ ] Final handoff records what ran, what passed, what remains incomplete and how to reproduce the demonstration.

