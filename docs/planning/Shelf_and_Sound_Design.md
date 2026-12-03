# Shelf & Sound — E-book Lending Library

**Project design · 1 December 2026**  
**Student:** Ephraim Hakizimana  
**Delivery:** Individual full-stack prototype, three weeks

## 1. Purpose and scope

A visitor decides whether to join the library. A member can borrow several e-books, open each from **My Loans**, read chapters in the browser, and return books individually. The librarian maintains the titles and chapter text that members read.

The first release focuses on a working e-book reader. Visitors see the home page and account options. Signed-in members get a title-and-author filter to help them choose a book to borrow. Public catalogue browsing, previews, audiobook playback and text-to-speech are future possibilities.

## 2. People and permissions

| Person | Permitted actions |
|---|---|
| Visitor | View the home page, register as a member, or sign in with an existing account. |
| Member | Find a title, borrow books, view personal active loans, read borrowed books, return individual books, and sign out. |
| Librarian | View, add, edit and remove catalogue titles, maintain ordered chapters, and sign out. |

Member and Librarian are the two authenticated roles. Public registration creates a Member account. Librarian privileges are assigned separately.

## 3. Member journey and lending rules

1. A visitor registers and signs in. A returning member signs in directly.
2. **My Loans** opens. A new member sees “You haven’t borrowed any books yet” and a **Borrow a book** button.
3. On **Borrow a book**, the member selects a title. After confirmation they can read immediately, choose another book, or open My Loans.
4. The reader opens the book’s first chapter and offers navigation between chapters.
5. The member returns a chosen title from My Loans. The other active loans remain available.

**Each loan belongs to one member and one book.** A member may hold three or more different books. The first release has no overall borrowing cap. A member can have only one active loan for a particular title at a time. Different members can borrow the same title simultaneously. Each loan expires 30 days after borrowing unless extended. A member may extend an active loan once, at any time strictly before its original deadline. Add 30 days to the original due time, giving 60 days in total. At or after the applicable deadline the loan expires and cannot be extended. A timely return permits immediate reborrowing. Expiry starts the title-specific waiting period below. Every request for chapter text requires an active loan owned by the signed-in member for that book.

**Example:** A member borrows A, B and C. Returning A removes it from My Loans and blocks subsequent chapter requests for A. B and C remain readable.

### Missed returns and borrowing the same title again

When an unreturned loan expires, remove the book from My Loans, end reading access, and retain the loan in SQL Server. Issue one expiry notice showing when the member can borrow that title again. The wait lasts one calendar month from the applicable due time (including any renewal). Use the same day and time the following month, or its last day if that day does not exist.

Apply the wait only to this member and title. Membership stays active, other titles remain available, and other members can borrow the same book. A timely return permits immediate reborrowing.

## 4. Screens and navigation

[Open the illustrated wireframe](https://chatgpt.com/library?file_id=libfile_a6855570e5208191bd9261db287a945c&account_id=personal)

The wireframe is an earlier walkthrough. The table incorporates the subsequent dashboard, search and footer proposals and is the intended direction for its next revision.

| Screen | Main content and interaction |
|---|---|
| Home | Explain the lending service. Offer **Become a member** and **Sign in**. |
| Register / Sign in | Labelled email and password fields, validation beside the affected field, and a route to the other account screen. |
| My Loans | Member dashboard with a **Borrow a book** action. Each active title shows its due date, **Read**, **Return**, and an **Extend loan** action when eligible. Show the revised due date after extension. Show an empty state when appropriate. |
| Borrow a book | Titles and authors, a title-or-author filter, and a Borrow action per available title. An existing personal loan links to My Loans. During a waiting period, display the next eligible borrowing date in place of Borrow. Show feedback when a search has no matches. |
| Loan confirmation | Name the borrowed book. Offer **Read**, **Borrow another book**, and **My Loans**. |
| Chapter reader | Show book title, chapter heading and readable text. Provide previous/next actions where a neighbouring chapter exists and a link back to My Loans. |
| Return confirmation | Name the selected book. Confirm ends its loan. Cancel preserves it. |
| Manage titles | Librarian dashboard for viewing titles, editing metadata and ordered chapters, and confirming removal. Explain when active loans block removal. |

Use consistent navigation and a shared footer. Members can reach My Loans and Borrow a book from the main navigation. Keep the reader in one comfortable text column. On phones, allow titles and actions to stack. Check keyboard navigation, form labels and visible focus during testing.

## 5. System design

Use React with JavaScript, Vite and Bootstrap for the frontend, a controller-based ASP.NET Core Web API on .NET 10 for application operations, ASP.NET Core Identity with cookie authentication for accounts, and EF Core with SQL Server for persistence.

| Responsibility | Design |
|---|---|
| Membership | Establish the authenticated user and role. |
| Collection | Maintain book metadata and ordered chapters. Supply the signed-in title list and filter. |
| Lending | Create and return loans, prevent duplicate active loans, and determine whether a member may access a title. |
| Reading | Use the lending access check before retrieving and returning chapter content. |

The browser sends the requested book and chapter identifiers. The API obtains the member identity from the authenticated session and verifies that the chapter belongs to the loaned book. Keep chapter text behind this API. A future audio endpoint could reuse the same book-level entitlement. Separate these responsibilities inside one application for the prototype.

### Database relationships

~~~mermaid
erDiagram
    USER ||--o{ LOAN : holds
    BOOK ||--o{ LOAN : concerns
    BOOK ||--|{ CHAPTER : contains
    LOAN ||--o| EXPIRY_NOTICE : triggers
~~~

#### How to read the diagram

ER stands for **entity–relationship**. Each box represents a kind of record, such as a book or a loan. Each line connects two kinds of records. To read a line, start at one box and look at the symbols beside the **other** box. For example, start at `BOOK` and follow *contains* to `CHAPTER`. The bar and three-pronged fork beside `CHAPTER` mean that each book contains **one or more chapters**.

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
| Book and chapter | A book contains one or more chapters. | Each chapter belongs to exactly one book. |
| Loan and expiry notice | A loan can trigger zero or one expiry notice. A timely return generates zero. | Each expiry notice refers to exactly one loan. |

**Why does a loan have its own box?** Imagine two members borrow *The Harbour*. The database stores one book record and two loan records. Each loan identifies the member and has its own due date. When one member returns the book, that loan ends and the other member can keep reading.

| Entity | Key data and constraints |
|---|---|
| User | Identity user ID and account details. Identity manages roles. |
| Expiry notice | Unique loan ID, expiry time and next eligible borrowing time. The loan identifies the member and title. |
| Book | Book ID, title, author and optional archive time. |
| Chapter | Chapter ID, book ID, chapter number, heading and text. Chapter number is unique within a book. |
| Loan | Loan ID, member ID, book ID, borrowed time, due time, optional extension timestamp and optional return timestamp. A loan is active only while unreturned and before its due time. |

Serialize borrowing decisions for the same member and title within a transaction, checking for an active loan and for an expired loan whose one-month waiting period is still in effect. Apply the single extension atomically. Store chapter text and loan history in SQL Server. Keep returned and expired loan rows when a member borrows again. Block title removal while any member holds an active loan.

## 6. Implementation decisions

**Expiry and history.** Show an expiry notice in My Loans even when the active list is empty. On dashboard access, reconcile expired loans and insert missing notices once per loan. Use UTC for decisions and display times in the member’s local time. Archive a title only when its active loans have ended. Coordinate archive and borrow in the same book-level transaction so both operations cannot succeed concurrently.

**Project organization.** Keep the React client, one backend project and two .NET test projects in the same repository. Group backend code by feature under `src/ShelfAndSound.Api/Features/`: Accounts, Catalog, Lending and Reading. Keep EF Core configuration, migrations and seed data under `Data/`. Mirror the feature names in the React client. Keep shared feature contracts and module discovery under `Extensibility/`.

**Dependency injection.** Use constructor injection and ASP.NET Core’s built-in DI container. Lending owns `ILoanAccessService`. Reading receives it and uses it on every request for chapter text. Register database-backed services with scoped lifetimes. Inject `TimeProvider` to test the instant a loan expires. Controllers handle HTTP, while lending rules have one authoritative implementation.

**Adding a player later.** The e-book module contributes a **Read** action through `IBookActionProvider`. My Loans displays the actions supplied for each title. Discover backend modules and their service registrations at startup. Discover frontend feature entries through a Vite file convention so each module supplies its action identifier and route. A future audio module can contribute **Listen**, its player and a protected playback endpoint through new files alone. That endpoint must check the same lending entitlement as the reader.

**Design check.** Add a test-only provider, endpoint, action and view through new files. Confirm that an eligible member can open both actions, that direct access without entitlement is denied, and that existing e-book and lending tests pass. Installing this feature must require zero edits to existing production files, including startup, My Loans and route registration.

[Revised task specification](https://chatgpt.com/space/page_4f77225a1e048191868445ac2d5dbd5b) · [Project folder guide](https://chatgpt.com/space/page_f9dc0d5bc6dc8191a80754d0efe11735)

## 7. Development and verification

| Week | Daily work | Demonstrable outcome |
|---|---|---|
| 1 — Design and setup | D1 settle lending rules and prioritise issues. D2 align wireframe and diagrams. D3 connect React, API and SQL Server. D4 implement registration and sign-in. D5 verify role-specific views and API permissions. | A member can sign in and a librarian can access collection management. |
| 2 — Lending and reading | D6 implement catalogue editing and member filtering. D7 implement 30-day borrowing and due dates in My Loans. D8 build the chapter reader. D9 implement returns, one-time extensions and expiry-aware chapter access checks. D10 test the complete journey. | Borrow multiple titles, read chapters, and return one independently. |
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
- Verify that only librarians can change titles and that an active loan blocks removal.
- Demonstrate a librarian adding a title with chapters, a member borrowing it, and the reader displaying the saved text.

Track implementation in GitHub Projects. The final submission includes source code, a README with local setup and run instructions, database setup material as needed, the project plan and presentation. The demonstration should cover the member journey, technical architecture, one challenge and its solution, and a future improvement.
