# Shelf & Sound · A developer’s journal

**Ephraim Hakizimana · Updated 16 December 2026**

## Resume here — Prepare the demonstration

The final entry records the iPad Mini simulation and the portrait correction. Next, check the repository and README against the running project, prepare the presentation and rehearse the demo. Retest landscape after the last patch. Keep the intermittent SQL timeout and physical tablet checks open.

## Earlier investigation — Original EPUBs on demand

**When resuming the loading investigation.** Check the installed epub.js version and the active EpubReader.jsx. Test directory mode with an unpacked, trusted EPUB in a private development fixture. Use the browser Network panel to see which files load on opening and after navigation. Do this before creating tables or installing the earlier storage packages.

**Where we stopped.** The original reader calls /file and buffers the whole publication. One 17.74 MiB retrieval took 2.881 seconds on the server and a later attempt timed out. The cause remains unconfirmed. We verified 37 plain-text sections across three titles. They cannot reproduce the publisher’s illustrations or styling. The requirement applies to every book. Keep the original reading order, markup, CSS, fonts, illustrations and bookmarks.

**Leading proposal, still untested.** See project design §11. Keep epub.js. Treat each original publication resource as a separately retrievable unit. The archive, plain-text reader and local storage experiments are separate from this test. No new migration has been applied for the resource design. Work one step at a time. The earlier plan deferred CSS, local storage and PDF work. Frontend styling resumed on 16 December. PDF implementation follows the presentation.

**Files already reviewed.** The five model and importer files are in needed_files.zip. The session also includes LoanService.cs, ReaderController.cs and the original EpubReader.jsx. Several experimental copies exist. Confirm which version is running before replacing files.

If I reopen Shelf & Sound months from now, the quickest way to recover my place is to run the public catalogue from **Day 3**, then repeat the two-reader experiment from **Day 4**. Together they exercise the React client, the API, SQL Server and a real browser session.

The days follow the development plan. Some work spanned several calendar dates. Days 1 and 2 reconstruct the planning and design from saved documents. Days 3 and 4 describe the running prototype and the checks we performed. The steps assume an existing project checkout. The original commit IDs, exact package versions and first migration name were not captured in these notes.

## Day 1 — Turn the idea into testable work

**Starting question.** What could one person build and demonstrate in three weeks? We chose an e-book lending library. A visitor can become a member, a member can borrow and read, and a librarian will maintain books and chapters. The name leaves room for audiobooks later. The first demonstration centers on written chapters.

**What we produced.** We prepared the project plan for the teacher, identified React with Vite and Bootstrap as the frontend, and created a private GitHub project board. The task specification records expected behaviour in enough detail to settle questions such as what happens to other loans when a member returns one book.

**How to reconstruct the planning exercise.**

1. Start with one complete journey. A librarian supplies a book and its chapters. A member finds the title, borrows it, opens a chapter and returns that particular book.
2. Assign responsibility. React presents the screens. The C# API establishes identity and decides whether a request is allowed. SQL Server retains the records through EF Core.
3. Split the journey into small issues. For registration, separate storing accounts, exposing the endpoints, submitting the React forms and displaying the authenticated email.
4. Give each issue an observable result. “Registration works” leaves room for interpretation. “Register the same email twice, observe an error and count exactly one database row” gives a future developer a repeatable check.

**Decision worth remembering.** The lending design permits several different titles per member and simultaneous loans of the same e-book to different members. One member can hold only one active loan for a particular title. These were design decisions at this stage. The Day 4 prototype verifies accounts and catalogue access.

[Project plan](https://chatgpt.com/library?file_id=libfile_bcd7fce7bb5c8191aefa3b46f056f548&account_id=personal) · [Task specification](https://chatgpt.com/library?file_id=libfile_ec4b0a4c8afc81918e071fe231100d0c&account_id=personal)

## Day 2 — Follow a reader through the design

**What we produced.** We worked through the sitemap, wireframe, UML diagrams and entity–relationship diagram. We added explanations of diagram symbols so that the design can be read again without first relearning the notation.

**How to replay the design walkthrough.**

1. Open the wireframe and follow the member from sign-in to **My Loans**, then to a book and its reader. Trace the return action back to the selected loan. The wireframe uses example titles and dates to illustrate those screens.
2. Open the class diagram. Pick the member, book and loan. Read the numbers beside each relationship first. A multiplicity of `0..*` means zero or more. Read the opposite end as well to see which object a single loan belongs to.
3. Open the database diagram in the design document. Imagine two members borrowing *The Harbour*. Draw one book row and two loan rows. Each loan identifies its own member and due time. Returning one loan therefore leaves the other reader’s loan active.
4. Check the chapter relationship. Each chapter belongs to a book and has an order within it. In the intended reader, the API checks the member’s active loan before returning chapter text. Seeing a title in the catalogue grants no chapter access by itself.

**Design change to remember.** The written design described public catalogue browsing as future work. The later Day 4 acceptance checklist explicitly required signed-out visitors to browse the catalogue. The implemented prototype follows that later decision and displays the title list publicly. Use the Day 4 check to reproduce current behaviour.

[Wireframe](https://chatgpt.com/library?file_id=libfile_a6855570e5208191bd9261db287a945c&account_id=personal) · [Class diagram](https://chatgpt.com/library?file_id=libfile_d740ec4d14d481918dd908926111e16f&account_id=personal) · [Design and ER diagram](https://chatgpt.com/library?file_id=libfile_9212a298bf6081918bf85a14becde13e&account_id=personal)

## Day 3 — Connect React, the API and SQL Server

**Goal.** Make a browser request travel all the way to the catalogue and display what came back. An empty database was enough to exercise the loading, success and error paths separately.

| Piece | Where to look | What it does |
|---|---|---|
| Solution | `ShelfAndSound.slnx` | Opens the backend solution in Visual Studio. Run `dotnet sln ShelfAndSound.slnx list` in its folder to inspect project membership. |
| API startup | API project’s `Program.cs` | Registers the database context with SQL Server and maps controllers. The connection string is named `DefaultConnection`. |
| Database | `ShelfAndSoundDbContext` | Connects the Identity user model and the `Books` set to the database. Our local database was `ShelfAndSoundDb` on `localhost\SQLEXPRESS`. |
| Development proxy | `shelf-and-sound-web/vite.config.js` | Forwards requests whose path starts with `/api` to `https://localhost:7065`. |
| Catalogue screen | `shelf-and-sound-web/src/App.jsx` | Fetches `/api/books` and renders each book’s title and author. |

**Run it again on Windows.**

1. Open the solution in Visual Studio. If it opens in Folder View, use **File → Open → Project/Solution** and select the solution file. Check the API’s configured database connection. On a new machine, use the repository’s existing migrations against your local development database before testing.
2. Start the API with **F5**. In Postman send **GET** to `https://localhost:7065/api/books`. Confirm the response is a JSON list. If the API starts on a different HTTPS port, use its actual port here and update the proxy target to match.
3. Open File Explorer in `shelf-and-sound-web`, where `package.json` lives. Type `cmd` into the address bar and press Enter. On a fresh checkout install dependencies first (`npm ci` if the project contains a matching package-lock.json). Run `npm run dev` and open the **Local** URL printed by Vite.
4. Watch the catalogue. In `App.jsx`, `books === null` means the request is loading. A successful response of `[]` yields **No books in the catalogue yet.** A failed request yields **Could not load the catalogue. Please try again.** The distinction tells you whether to investigate connectivity or the database contents.

**Why the URL is short.** React calls `fetch('/api/books')`. The browser sends the request to Vite, which forwards it to the API. The proxy setting `secure: false` lets the local Vite proxy accept the ASP.NET development certificate. The same proxy covers the account routes introduced on Day 4.

**Observed result.** The catalogue loaded successfully and displayed its empty state. Showing an actual SQL Server title in React remains a separate Week 1 milestone.

## Day 4 — Register a reader and prove the cookie works

**Goal.** A visitor should be able to create an account, sign in and see the email address that the API associates with their session. The catalogue should remain accessible while signed out.

### Connect Identity to the API

The API uses `AddIdentityApiEndpoints<IdentityUser>()` with `AddEntityFrameworkStores<ShelfAndSoundDbContext>()`. The context derives from `IdentityDbContext<IdentityUser>`, so Identity can store accounts in SQL Server. In startup, authentication runs before authorization. This mapping explains the common prefix in every request below:

```csharp
app.MapGroup("/api/auth").MapIdentityApi<IdentityUser>();
```

| Request | Input or credential | What success establishes |
|---|---|---|
| POST `/api/auth/register` | JSON containing email and password | Identity accepted the new account. The reader can now sign in. |
| POST `/api/auth/login?useCookies=true` | JSON containing the registered credentials | Identity accepted the credentials and issued a sign-in cookie. |
| GET `/api/auth/manage/info` | The saved cookie, with an empty request body | The API recognizes the reader on a separate request. |

### Prove the backend first in Postman

1. Start the API. In Postman sign in using the POST route above, prefixed with `https://localhost:7065`. Select **Body → raw → JSON** and supply the test account’s email and password.
2. Click the **+** beside the request tabs. Leave the new request on **GET** and enter `https://localhost:7065/api/auth/manage/info`. Keep the hostname consistent so Postman can send the stored cookie.
3. Click **Send**. Our result was **200 OK**, with `"email": "reader@example.com"` and `"isEmailConfirmed": false`. That second field records whether the email address has been verified. This project’s current settings allowed the reader to sign in.

The GET is the important experiment. It carries no email or password in its body. The email in the response therefore tells us which reader the API recognized from the session.

### Connect the browser

Create `ReaderAccount.jsx` alongside `App.jsx` in the React client’s `src` folder. Import it from `./ReaderAccount.jsx` and render `<ReaderAccount />` between the page title and the catalogue. The working catalogue can now load independently of the account check.

To reconstruct the component, follow the order of its requests:

1. **On page load**, call GET `/api/auth/manage/info` in `useEffect`. A 401 means the visitor can use the sign-in form. On success, store the returned reader and render their email. Abort the pending request when the component unmounts.
2. **On registration**, prevent the default form submission and POST the trimmed email and password as JSON. Set the header `Content-Type: application/json`. After success, switch the form to sign-in, keep the email, clear the password and display **Account created. Sign in with your new password.**
3. **On sign-in**, POST the same fields to the cookie login route. On success call the account-info GET again. Render **Signed in as** followed by the email returned by the API. The browser has its own cookie storage, so this test requires signing in through React even if Postman already succeeded.
4. **On rejection**, clear both inputs for an incorrect password or a registration validation error. Keep the error visible. Identity supplies registration errors in the response’s `errors` object. An incorrect password returns 401 and the UI displays **Sign-in failed. Check your email and password.**

### Reproduce the four acceptance checks

| Test | Procedure | Observed outcome |
|---|---|---|
| Register and sign in | Use a private browser window, choose **Create an account**, register a fresh test email, then sign in. | The private window displayed **Signed in as reader2@example.com.** Refreshing the first reader’s session had also preserved their sign-in. |
| Reject a duplicate | While signed out, register the same email again with a valid password. Run the count below. | React displayed duplicate username and email messages. SQL Server counted one account. Identity used the email as the username too. |
| Reject an incorrect password | In a fresh private session, enter the registered email and an incorrect password once. | The form remained visible with the error. We adjusted the React state so both fields clear after rejection. |
| Browse while signed out | Open the React page in a fresh private session before signing in. Inspect the catalogue below the form. | The catalogue displayed its successful empty state. |

To start a new private session on the development machine, close all existing private windows, then press **Ctrl + Shift + N**. When repeating the successful registration test later, choose a fresh email. Reusing an existing email deliberately exercises the duplicate test.

### Check the database directly

In Visual Studio, open **View → SQL Server Object Explorer**. Expand the server and **Databases**, right-click **ShelfAndSoundDb**, choose **New Query**, paste the SQL below, then click the green **Execute** triangle. The API can keep running.

```sql
SELECT COUNT(*) AS AccountCount
FROM dbo.AspNetUsers
WHERE NormalizedEmail = 'READER2@EXAMPLE.COM';
```

Read this query from the table outward. `FROM` selects the Identity users table. `WHERE` keeps rows matching this account’s normalized email. `COUNT(*)` counts those rows, and `AS AccountCount` labels the result. We observed **1** after the rejected registration. We used SQL for this one-time inspection because it answered the question without changing the C# backend.

## Day 5 — Assign roles and verify librarian-only access

### Establish the starting state

In SQL Server Object Explorer we confirmed that ShelfAndSoundDb contained dbo.AspNetRoles and dbo.AspNetUserRoles. The first table defines the available roles. The second links a specific user ID to a role ID. The role table was initially empty.

### Configure the API

1. In Program.cs add `.AddRoles<IdentityRole>()` before `.AddEntityFrameworkStores<ShelfAndSoundDbContext>()`. In Data/IdentityRoleSetup.cs create a service scope and resolve RoleManager<IdentityRole>. For Member and Librarian, call RoleExistsAsync before CreateAsync, checking the result for errors. Call `await IdentityRoleSetup.InitializeAsync(app);` immediately after building the application.
2. Run the API, query the role counts, then restart and repeat. Each role appeared once. During debugging we verified the running context targeted localhost\SQLEXPRESS and ShelfAndSoundDb. A breakpoint before the role-creation loop pauses startup. Continue with F5 before rerunning the query.
3. In Data/MemberUserStore.cs override CreateAsync. Look up the MEMBER role ID, add the new user/role link to the context and let the base store save the account and link together. Register this store using AddUserStore<MemberUserStore>() after the EF store registration. The server chooses Member for new registrations.
4. Register a separate librarian test account normally. Query its ID, then set DevelopmentAccounts:LibrarianUserId in the API project's local User Secrets. In IdentityRoleSetup, after creating the roles, use a Development environment check, FindByIdAsync, IsInRoleAsync and AddToRoleAsync to grant Librarian to the selected account. Restart and sign in again to obtain a cookie with the updated role.
5. Map GET /api/librarian/access in Program.cs and apply `.RequireAuthorization(policy => policy.RequireRole("Librarian"))`. Its successful response contains the message “Librarian access granted.” Keep GET /api/books public.

### Verify the database

```sql
SELECT u.Email, r.Name AS RoleName
FROM dbo.AspNetUsers AS u
LEFT JOIN dbo.AspNetUserRoles AS ur ON ur.UserId = u.Id
LEFT JOIN dbo.AspNetRoles AS r ON r.Id = ur.RoleId
ORDER BY u.Email, r.Name;
```

The librarian initially had Member alone. After backend assignment the same account had Member and Librarian. reader3@example.com and reader4@example.com had Member. Earlier accounts reader@example.com and reader2@example.com showed NULL because registration had preceded automatic assignment. Use reader3@example.com for the repeatable ordinary-member test.

### Replay the Postman checks

Use https://localhost:7065. For the visitor checks, remove localhost's Identity cookie and select No Auth. To switch accounts, POST the account email and password as raw JSON to /api/auth/login?useCookies=true. After a successful login, send the protected GET using the cookie. GET /api/auth/manage/info can confirm which account Postman is using.

| Session | Request | Recorded status |
|---|---|---|
| Signed-out visitor | GET /api/librarian/access | 401 Unauthorized |
| Signed-in account without Librarian | GET /api/librarian/access | 403 Forbidden |
| Librarian | GET /api/librarian/access | 200 OK |
| Signed-out visitor | GET /api/books | 200 OK |

The 403 was reported and the member criterion was checked on the board. The email in that particular cookie was not separately recorded. The SQL result establishes reader3 as an ordinary Member for a repeat test.

### Registration form refinement

ReaderAccount.jsx gained a Show password checkbox. After a weak registration password, retain the email, clear the password and display the API validation messages. After successful registration, clear both fields so the visitor can sign in later. These updates supersede the corresponding Day 4 form behaviour.

## Where to resume

The role check is complete. Displaying an actual database title in React is still a separate Week 1 milestone. Include this Day 5 chapter with the role changes in the repository commit.


## Day 6 — Catalogue management and search

### Sign in as the librarian in Postman

Postman and the browser running React each keep their own cookies. When testing the API in Postman, sign in through Postman so its subsequent requests carry the librarian’s Identity cookie.

1. Start the API in Visual Studio. In Postman, open the existing **POST** request to `https://localhost:7065/api/auth/login?useCookies=true`.
2. Select **Body → raw → JSON**. Replace both placeholders below with the credentials for the existing librarian test account.

   ```json
   {
     "email": "<librarian email>",
     "password": "<librarian password>"
   }
   ```

3. Click **Send**. Expect **200 OK**. Postman stores the login cookie and sends it automatically on subsequent requests to this API.
4. To check which account is active, send **GET** `https://localhost:7065/api/auth/manage/info` and check the returned email. To verify its role, send **GET** `https://localhost:7065/api/librarian/access`. Expect **200 OK** and “Librarian access granted.” A **401** means the request has no valid sign-in cookie. A **403** means the signed-in account lacks the Librarian role.

### Add a sample book and verify it

1. In a separate Postman tab, choose **POST** and enter `https://localhost:7065/api/books`. Select **Body → raw → JSON** and enter the sample below.

   ```json
   {
     "title": "The Harbour",
     "author": "M. Lind"
   }
   ```

2. Click **Send** once. Expect **201 Created**. Copy the generated book ID from the response.
3. Open the existing **GET** request for `https://localhost:7065/api/books` and click **Send**. Check that the list contains *The Harbour* by M. Lind with the same ID. Tick Task 1 after this check succeeds.

**Progress recorded so far.** Before adding the sample book, the catalogue returned **200 OK** with an empty list (`[]`). The librarian subsequently added the book and verified its ID in the catalogue.

### Catalogue editing and archiving

POST and PUT share SaveBookRequest. A librarian updated *The Harbour* to display M. A. Lind and saved Lind as its AuthorSortName. PUT returns 200 OK with the saved details. DELETE archives a book by setting ArchivedAt in UTC. The archive test book disappeared from the public catalogue while *The Harbour* remained visible.

### Public catalogue search

The React page starts with empty search controls. Visitors can submit a partial title or author name, or enter one letter and choose Title or Author surname. Both forms call GET /api/books/search. Searching for `arb` found *The Harbour*. The first-letter checks used T for the title and L for Lind. An unmatched search displays a no-results message, and Clear search restores the initial screen.

### Verify who can edit a book

Use the same PUT URL and JSON body for each check so that only the session changes.

| Postman session | How to repeat the check | Observed PUT result |
|---|---|---|
| Signed-out visitor | Delete the localhost Identity cookie and send the existing PUT request. | 401 Unauthorized |
| Ordinary member | Sign in as reader3@example.com using the cookie login request above. Keep the cookie and resend the same PUT. | 403 Forbidden |
| Librarian | Sign in with the librarian account and send the edit with the correct book ID. | Edit succeeded |

The member result confirms that signing in alone does not grant edit permission. Day 6 catalogue management, React search, and the edit permission checks are complete.

## Day 7 — Borrowing, returns and My Loans (9 December 2026)

Added the Loans table in SQL Server. Each loan links one member to one book and stores its borrowing time, due time and optional return time. The signed-in member can borrow through POST /api/me/loans, list active loans through GET /api/me/loans and return an individual loan through POST /api/me/loans/{loanId}/return. Returning a loan sets ReturnedAt and preserves the history row.

| Check | Result |
|---|---|
| Borrow The Harbour as reader3 | 201 Created. Borrowed 9 December 2026, due 8 January 2027. |
| Repeat the borrow as reader3 | 409 Conflict with already_borrowed. |
| Test a legacy account without the Member role | Account information returned 200, but the loans request returned 403. After reader2 was registered again, the role query showed Member. |
| Borrow the same title as reader2 | React displayed the due date under My Loans while reader3 held a separate loan. |
| Return reader2’s loan | The API accepted the return. A repeated return received 409, and reader2’s active-loan query returned an empty list. The React Return button displayed a title-specific confirmation. Reader3 retained the separate loan. |
| Attempt to borrow while signed out | The Postman check was reported complete. Expected response: 401 Unauthorized. The exact observed status was not reported. |

React now supports cookie sign-out, Borrow in catalogue results, and Return under My Loans. Signing out clears the reader’s displayed loan data. The next planned feature is the chapter reader.

## Day 8 — Building the chapter reader (10 December 2026)

### How EF Core connects chapters to books

In `ShelfAndSoundDbContext`, the following method describes how chapters map to the database. EF Core calls it when building the model and normally caches the model across requests.

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
   base.OnModelCreating(modelBuilder);

   var chapter = modelBuilder.Entity<Chapter>();

   chapter.HasOne<Book>()
      .WithMany()
      .HasForeignKey(c => c.BookId);

   chapter.HasIndex(c => new { c.BookId, c.ChapterNumber })
      .IsUnique();
}
```

**The method signature.** `protected` makes the method accessible inside the class and its derived classes. `override` supplies this context’s implementation of an inherited method. `void` means the method returns no value. It configures the model through the supplied `ModelBuilder`.

**The call to the base class.** Our context inherits from `IdentityDbContext<IdentityUser>`. Calling `base.OnModelCreating(modelBuilder)` applies Identity’s configuration for users, roles, keys, and relationships. We then add the chapter rules to the same model.

**The chapter variable.** `modelBuilder.Entity<Chapter>()` returns an `EntityTypeBuilder<Chapter>`. The variable `chapter` therefore represents the configuration for the whole entity type. Each rule we set through it applies to every chapter.

**The book relationship.** Read the chain from the chapter’s point of view. `HasOne<Book>()` says a chapter has one book. `WithMany()` says that book can have many chapters. The empty parentheses allow us to describe this relationship without adding a chapters collection to the `Book` class. In `HasForeignKey(c => c.BookId)`, the lambda selects the chapter property that references `Book.Id`. Two chapters of *The Harbour* have different chapter IDs and share the same book ID.

**The unique index.** `new { c.BookId, c.ChapterNumber }` selects two properties together. After the migration is applied, SQL Server enforces uniqueness for that pair.

| Book | Chapter number | Result |
|---|---:|---|
| The Harbour | 1 | Allowed |
| The Harbour | 2 | Allowed |
| Winter Letters | 1 | Allowed because it belongs to a different book |
| The Harbour | 1 | Rejected because this book already has chapter 1 |

When the reader requests chapters for a book, use `.OrderBy(c => c.ChapterNumber)` in the query to display them in reading order.

### Implementation and verification

Applied the `AddChapters` migration to SQL Server. During development, `Data/BookContent/HarbourChapterSeed.cs` adds any missing sample chapters for *The Harbour*. The Immediate Window could not evaluate the original LINQ expression, so we ran the query in C# and inspected its result in Watch. It contained chapter 1, *The Last Ferry*, and chapter 2, *Below Deck*, in that order. We then removed the temporary query from `Program.cs` and kept the seed call.

The React **Read** button uses the selected loan ID from **My Loans**. The API lists chapter numbers and titles at `GET /api/me/loans/{loanId}/chapters` and serves one chapter’s text at `GET /api/me/loans/{loanId}/chapters/{chapterNumber}`. Each request checks that the signed-in member owns the loan, the loan has no return timestamp, and its due time is still in the future.

| Check | Result |
|---|---|
| Open both chapters as reader3 | The chapter list was in reading order. Both detail requests returned the matching title and text. |
| Request chapter 3 | 404 with `chapter_not_found`. |
| Open reader3’s chapter URL as reader2 | 404 with `loan_not_found`. The response did not disclose another member’s loan details. |
| Open reader2’s own returned loan | 403 with `loan_not_active`. |
| Request chapter text after signing out in Postman | 401 with `sign_in_required` and “Please sign in to read this chapter.” No chapter text was returned. |
| Navigate in React | Read opened chapter 1. Previous was disabled on the first chapter and Next on the last. Moving back to chapter 1 and selecting Back to My Loans completed the navigation check. |

Updated logout to return HTTP 200 with “You have signed out successfully.” The React account component displays that confirmation for five seconds. If the session has already ended, it displays “You are already signed out.”

### Day 8 outcome and next step

All six Day 8 checklist items are complete. Day 9 covers loan renewal and expiry. Start with one extension per active loan, adding 30 days to its original due date. A later delivery check is to make the sample collection reproducible on a fresh database: today’s chapter seed looks up the ID of the book already in the development database.

## Day 9 — Loan renewal and expiry (10 December 2026)

A member can now extend an active loan once. The API checks ownership, return status, due time and the nullable `ExtendedAt` field in one conditional SQL update. A successful extension adds 30 days to the original due date. React shows the revised date and removes the Extend button. Reader3’s copy of *The Harbour* moved from 8 January to 7 February 2027.

The new expiry-notice table uses the loan ID as its primary key. When My Loans requests `GET /api/me/notices`, the service records any missing notices for expired, unreturned loans. Eligibility to borrow that title again begins one calendar month after the loan’s actual due time.

| Verification | Observed outcome |
|---|---|
| Two simultaneous extension requests | One succeeded, the other received `already_extended`, and the saved due date advanced by 30 days once. |
| Exact deadline using TestClock and SQL Server | Reading succeeded one tick before expiry. At the deadline the active list excluded the loan, and reading, returning and extending were denied. Repeating the notice request produced one saved notice. |
| Reborrowing boundary | The same member was blocked one tick before eligibility and could borrow at the exact eligibility time. During the wait another member could borrow the same book, and the original member could borrow a different title. |
| React expiry notice | We moved only the dedicated expirytest loan’s dates back by 31 days. The active-loans endpoint returned an empty list. My Loans displayed one notice for *The Harbour* after refresh, with expiry on 9 December 2026 and eligibility on 9 January 2027. |

All five Day 9 checklist items are complete. Day 10 covers librarian title and chapter editing, archive protection for active loans, and reproducible sample data.

### How to repeat the Day 9 tests

#### 1. Run the two SQL Server integration tests

From the repository folder containing `ShelfAndSound.slnx`, use a .NET SDK that can build the .NET 10 projects and a running `localhost\SQLEXPRESS` instance. The tests use Windows integrated authentication. The Windows account running the tests needs permission to create and drop a database on that instance. Each test migrates a new `ShelfAndSound_Test_<GUID>` database and deletes it in a `finally` block. The API and React development servers are unnecessary for this part.

```powershell
dotnet test .\tests\ShelfAndSound.IntegrationTests\ShelfAndSound.IntegrationTests.csproj --filter "FullyQualifiedName~LoanRenewalConcurrencyTests|FullyQualifiedName~LoanExpiryTests" --logger "console;verbosity=normal"
```

Expected summary: **2 passed, 0 failed, 0 skipped**. To isolate a failure, keep only the relevant class name in the filter. The test classes and `TestClock.cs` live in `tests/ShelfAndSound.IntegrationTests`. The project references the API. The tests call the real `LoanService` against SQL Server. They create their own users, books and loans, so existing catalogue IDs and passwords are unnecessary.

**Expiry and waiting period.** In `LoanExpiryTests`, the clock starts at 9 December 2026, 11:02:53.4813916 UTC. The test seeds a reader, *The Harbour* and chapter 1, then borrows the book. One .NET tick is 100 nanoseconds. Only the injected clock advances.

| Set the clock to (UTC) | Operation | Expected result |
|---|---|---|
| 9 Dec 2026, 11:02:53.4813916 | Borrow the title. | Original due time is 8 Jan 2027 at the same time of day. |
| 8 Jan 2027, 11:02:53.4813915 | Extend, then immediately extend again. | First request moves the deadline to 7 Feb and returns `CanExtend = false`. Second raises `already_extended`. |
| 8 Jan 2027, 11:02:53.4813916 | Retrieve expiry notices at the original deadline. | No notice. The extension is already in effect. |
| 7 Feb 2027, 11:02:53.4813915 | Read chapter 1, list active loans, retrieve notices. | Chapter title is *The Last Ferry*, one active loan exists and notices are empty. |
| 7 Feb 2027, 11:02:53.4813916 | List loans, read, return and extend. Request notices twice. | Active list is empty. Read and Return raise `loan_not_active`; Extend raises `loan_expired`. Both notice requests return the same loan ID and dates. The table contains one row. |
| 7 Mar 2027, 11:02:53.4813915 | Try three borrows at the same instant. | Original member/title pair receives `waiting_period`. Another member can borrow *The Harbour*. The original member can borrow *Winter Letters*. |
| 7 Mar 2027, 11:02:53.4813916 | Original member borrows *The Harbour* again. | A different loan ID is issued. Exactly two history rows belong to that member for that title. |

**Concurrent renewal.** In `LoanRenewalConcurrencyTests`, a member borrows a book on 10 December 2026 at 12:00 UTC. Five days later, two tasks each create their own database context and loan service. Both await the same start signal. The test releases them together and awaits both results. Either task may win. Assert exactly one success and one `already_extended` outcome. Query the loan using a third context: its due date must equal the original due date plus 30 days, and `ExtendedAt` must equal the simulated renewal instant. Sending two requests one after the other in Postman checks repeated use; the two-context test covers overlapping requests.

#### 2. Verify renewal through Postman and React

1. Apply the repository migrations to the local development database, including `AddLoanExtendedAt` and `AddExpiryNotices`. Start the API and React client as described in the project setup. The original API base URL was `https://localhost:7065`. Use the URL printed by your API if its port differs. Ensure a catalogue title is available and register an ordinary Member test account.
2. In Postman send `POST /api/auth/login?useCookies=true` to the API. Choose **Body → raw → JSON** and supply the test account’s `email` and `password`. Expect 200 and keep the localhost cookie. The browser has a separate cookie session.
3. Obtain a fresh active loan. Use `GET /api/books` to find the book ID, then `POST /api/me/loans` with `{"bookId":"<book GUID>"}`. Expect 201. Send `GET /api/me/loans`, find the title, and record its **loanId**, full **dueAt** and **canExtend**. Begin with `canExtend: true`.
4. Send `POST /api/me/loans/{loanId}/extend` with **Body → none**. Expect 200, the original due time plus exactly 30 days and `canExtend: false`. Repeat the identical POST. Expect 409 with code `already_extended`. A new GET of My Loans should show the same revised due time.
5. Sign in through React as that member. Verify the revised date and that Read and Return are available. To exercise the **Extend button** itself, borrow a fresh title or use a second member with a fresh loan. Note its due date, click Extend once, check the confirmation and revised date, and reload. The revised date persists and Extend is absent.

#### 3. Verify an expiry notice in the browser

1. Register a dedicated test member (the original run used `expirytest@example.com`), sign in through React and borrow *The Harbour*. Use an account with just this one loan to reproduce the empty active-loan list. Leave the loan unextended and unreturned.
2. In browser DevTools open **Network**, refresh, select the successful **GET /api/me/loans** (status 200), and open **Response**. Copy this borrowing’s `loanId` and full `dueAt`, including fractional seconds and offset. A fresh loan has `canExtend: true`. The book ID is shared by different members.
3. In SSMS, connect to the local development instance. For a newly borrowed 30-day loan, the following adjustment moves both dates back 31 days so the loan has just expired. Substitute the current test account, loan ID and original due timestamp. This changes the selected test loan’s dates permanently. The guards limit the update to the intended fresh loan; rerunning it with the original timestamp will match zero rows.

```sql
USE [ShelfAndSoundDb];

DECLARE @loanId uniqueidentifier = '<loanId from GET /api/me/loans>';
DECLARE @dueAt datetimeoffset(7) = '<full original dueAt>';
DECLARE @email nvarchar(256) = N'expirytest@example.com';

UPDATE loan
SET BorrowedAt = DATEADD(day, -31, loan.BorrowedAt),
    DueAt = DATEADD(day, -31, loan.DueAt)
OUTPUT inserted.Id AS LoanId,
       inserted.DueAt AS ExpiredAt,
       DATEADD(month, 1, inserted.DueAt) AS EligibleAgainAt
FROM dbo.Loans AS loan
JOIN dbo.AspNetUsers AS member ON member.Id = loan.MemberId
WHERE loan.Id = @loanId
  AND member.NormalizedEmail = UPPER(@email)
  AND loan.DueAt = @dueAt
  AND loan.ReturnedAt IS NULL
  AND loan.ExtendedAt IS NULL;
```

4. Expect **one output row**. Record its expiry and eligibility timestamps. If zero rows match, recheck the active account and copied values. Keep all WHERE conditions. In the original run the timestamps were `2026-12-09T14:51:26.0629306+00:00` and `2027-01-09T14:51:26.0629306+00:00`.
5. Refresh React while still signed in as the test member. In Network, `GET /api/me/loans` should return 200 with `[]`. The separate `GET /api/me/notices` should return 200 with one notice for that loan. Check the loan ID and compare `expiredAt` and `eligibleAgainAt` to the SQL output.
6. In **My Loans**, verify that the book has disappeared from the active list, the page says “You have no active loans,” and **Expiry notices** shows the title and both dates in local time. Refresh again. Pass if the same single notice remains. For a new run, use a fresh loan and its own timestamps.

## Day 10 — Save and resume a reading place (11 December 2026)

**Session objective achieved.** A reader can save a place in a borrowed e-book and resume there after reopening it. Ephraim confirmed the reader test passed.

### C# files behind Save my place

| File | What we changed and why |
| --- | --- |
| `ReadingBookmark.cs` | Added an entity with `MemberId`, `BookId` and a required `Location` string. The location identifies the reader’s place inside the EPUB. |
| `ShelfAndSoundDbContext.cs` | Added `DbSet<ReadingBookmark> ReadingBookmarks`. We configured the composite primary key `(MemberId, BookId)` so each member has one saved place per title. Foreign keys connect each bookmark to its Identity user and book. |
| EF Core migration `AddReadingBookmarks` | Created the SQL Server table with the three required columns, the composite primary key, both foreign keys and the index `IX_ReadingBookmarks_BookId`. |
| `ILoanService.cs` | Added `GetBookmarkAsync` and `SaveBookmarkAsync`. Both take the loan ID, signed-in member ID and cancellation token. Saving also takes the location string. |
| `LoanService.cs` | Implemented both operations. The service first finds the member’s active loan using `loan.Id == loanId`, then uses that loan’s book ID and the member ID to find the bookmark. The first save creates a row. A later save updates that row’s `Location`. |
| `ReaderController.cs` | Exposed GET and PUT at `/api/me/loans/{loanId}/bookmark`. GET returns the location in a `{ location }` response. PUT accepts `SaveBookmarkRequest.Location`, calls the service and returns HTTP 204 after a successful save. |

**How the React reader uses the API.** In `shelf-and-sound-web/src/EpubReader.jsx`, selecting **Save my place** sends the current EPUB location to the PUT endpoint. When the member opens that loan again, the reader requests the bookmark with GET. **Continue from saved place** uses the stored location, while **Start from beginning** opens the beginning of the book.

**Why we checked `loan.Id == loanId`.** The URL contains the loan ID from **My Loans**. That identifies the borrowing record used to check access. The bookmark itself belongs to the member and the title. Two members reading the same book therefore have separate saved places.

### Other C# work on 11 December

- **Reader and loan endpoints.** We added `ReaderController.cs` for chapter routes and updated `LoansController.cs` as part of that separation. We updated `Program.cs` to remove the `HarbourChapterSeed` startup step while retaining the database, Identity and loan-service registrations.
- **Librarian book entry.** We updated `SaveBookRequest.cs` to carry the edition and accept an uploaded EPUB or an HTTPS source URL. Validation requires exactly one source and rejects empty uploads. We retained `AuthorSortName` for catalogue sorting. The React form in `LibraryManagement.jsx` submits the book to `POST /api/books` and refreshes the catalogue after success.
- **Loan extension.** In `LoanService.cs`, we corrected `ExtendAsync` so it records the extension time in `ExtendedAt` and adds 30 days to the existing due date.

**How to repeat the test**

1. Sign in as a reader with an active e-book loan. Open **My Loans** and select **Read**.
2. Move to a passage beyond the beginning. Note the chapter and a few words from the passage so you can recognise it.
3. Select **Save my place** and leave the reader.
4. Open **My Loans** with the same account and select **Read** for the same title.
5. Compare the passage displayed with the one you noted. The test passes when the reader opens at the saved place.

**Planning note.** This closes the reading-bookmark objective. The earlier Day 10 plan also lists librarian title and chapter editing, archive protection for active loans, and reproducible sample data. Their completion status is unverified in this entry.

## Day 12 — Catalogue, archive and permanent deletion (14 December 2026)

**Design decision.** A librarian must move a book to the archive before permanently deleting it. There is no direct path from the catalogue to permanent deletion.

```mermaid
flowchart TD
    A[Library catalogue] -->|Remove from catalogue| B[Archive]
    B -->|Restore| A
    B -->|Confirm permanent deletion| C[Permanently deleted]
```

**How the workflow protects readers**

- **Archive.** An active loan blocks archiving. Once all loans have ended, the librarian can hide the book from the public catalogue. Setting `ArchivedAt` preserves the book, its content, bookmarks and loan history.
- **Restore.** The librarian can select one or several archived books. Clearing `ArchivedAt` returns them to the catalogue without another EPUB upload.
- **Delete permanently.** The librarian selects one archived book and confirms deletion. The API checks that the book is still archived and has no active loans. Deletion erases the book record, EPUB, chapters, bookmarks, past loans and expiry notices. The final box in the diagram represents an irreversible outcome. There is no recoverable copy in the application.

**Verification pending.** Test the workflow in the running application with disposable test books. Confirm that an active loan blocks archiving and the reader can still open the book. After return, archive the book and check that it disappears from the catalogue. Test single and multiple restoration. Verify that the API rejects direct permanent deletion of a catalogue book. Finally, archive a disposable book again, cancel deletion once, then confirm deletion and verify that the book and its related records are gone.

### Day 12 — Preparing for PDF and future formats

**What prompted the change.** We want members to borrow PDF books through the same **My Loans** screen they already use for EPUB. While discussing a PDF prototype, we realised that each additional format would introduce another decision in the controller and reader. We agreed to establish an extension point before installing PDF support.

**Principle.** “Program to an interface, not an implementation.” The Open/Closed Principle gives us a practical test. Can we add another format handler and register it without changing how borrowing, returns or loan extensions work?

```mermaid
flowchart TD
    A[Librarian submits a book] --> B[Import service selects a registered handler]
    B --> C[Validate content and prepare records]
    C -->|Invalid| D[Explain the error and leave the catalogue unchanged]
    C -->|Valid| E[Save the book and its content together]
```

**Work prepared.** The Phase 1 package moves EPUB package checks and chapter extraction into `EpubFormatHandler`. The controller calls `IBookImportService`. Its implementation receives `IEnumerable<IBookFormatHandler>` by dependency injection. A handler prepares content and the service commits once. We retained the existing database schema, Standard Ebooks source restrictions and EPUB reader.

**Evidence and limits.** Before refactoring, InvalidBook.epub produced an unreadable ZIP error and the catalogue retained its three original books. That is the baseline for the next test. Source comparisons verified that the package retains catalogue lookup, source retrieval, package checks and archive logic. Compilation and runtime regression tests on the new implementation are pending.

**Next steps**

- [ ] Register the two services in Program.cs, rebuild and repeat the EPUB tests in the package README.
- [ ] Introduce a React reader registry and remove remaining EPUB-only assumptions from generic upload validation.
- [ ] Evaluate BookContents against separate format tables before making a migration.
- [ ] Add PDF reading, page navigation, zoom and saved pages through the new contracts. Keep existing EPUB bookmarks usable.
- [ ] Verify access restrictions and the complete lending and archive workflow for both formats.
- [ ] Demonstrate how audio or another format could be introduced and explain the design in the presentation.

See **Shelf_and_Sound_Design.md, section 8** for the class diagram, the five SOLID principles, storage alternatives and acceptance criteria.

## 15 December 2026 — Separating file storage from loan access

**Problem.** Opening Alice's Adventures in Wonderland worked once in 2.881 seconds of backend retrieval, then timed out before the SQL reader returned. The 2 ms file-size check did not retrieve the bytes. A separate diagnostic snapshot showed SQL waits, but we did not establish the root cause. The development computer has 8 GB RAM.

**Decision.** Introduce IBookStorage and prepare verified local copies while retaining the SQL originals. Keep EPUB validation in the format handler and access checks in LoanService. Return a seekable stream through the existing ReaderController so the API can serve a local EPUB without allocating a full book-sized byte array. The browser continues to load the EPUB into memory.

**Implementation status.** Prepared the backend package, SHA-256 export, local storage self-test and rollback instructions. Source comparisons verified that the loan operations outside file retrieval are unchanged. Compilation, migration of actual files and performance testing are pending. See section 9 of the design document.

**How to repeat the test**

1. Follow the storage package README. Rebuild and run the local self-test with the web server stopped.
2. Run the offline export. Compare book IDs and sizes with BookEpubs. Require a verified count matching the source. Keep every SQL original.
3. Open the same active loan three times. Record storage source, access time, ready time and click-to-visible time. Compare with database-only reads.
4. Repeat access denial, bookmark, upload, archive and restore checks. Verify deletion on a disposable title only. Record results before concluding whether storage caused the delay.

### 15 December — Change of direction for EPUB reading

**Current priority.** Put the local storage rollout above on hold. The member should be able to open the saved passage without waiting for the entire EPUB. PDF implementation remains scheduled after the presentation.

**Design discussion.** We proposed one shared BookChunks table keyed by BookId and ChunkNumber. For an EPUB without useful headings, split at safe paragraph boundaries. Screen size and font size make fixed page groups unreliable. Keep the original file, store resources separately and preserve legacy bookmark locations. Reuse the active-loan rules for every content request.

**Engineering principle.** Program to an interface. IBookChunker prepares sections, a storage contract retrieves them and IBookReaderService coordinates authorised reading. The Open/Closed Principle guides future format additions. Section 10 of the project design contains the schema, request flow and acceptance checks.

**Presentation status.** One full-file retrieval took 2.881 seconds and a later attempt timed out. The root cause remains open. The chunked reader is a proposal. No migration or performance gain has been verified. First compare the existing chapter-text path with the original viewer, then test the illustrated and unchaptered cases.

### 15 December — Bootstrap spacing in the book editor

In `BookEditor.jsx`, the librarian needs to see which label belongs to each input. A small gap separates a label from its input. A larger gap separates the form fields from the action buttons.

| Example from the editor | Effect |
|---|---|
| `className="form-control mt-1"` | Adds a small space above the input, below its label. |
| `className="mt-2"` | Separates the editor container from the book details above it. |
| `className="d-flex gap-2 mt-3 flex-wrap"` | Adds space above the button group. The buttons have space between them and can wrap onto another line. |
| `className="text-start border rounded p-3"` | Adds space inside the form border on all four sides. |

#### How to read a spacing class

In `mt-2`, **m** means margin, **t** means top and **2** selects a size from Bootstrap’s spacing scale. Margin creates space outside the border. Padding creates space inside the border, between the border and the content.

| Side | Margin | Padding | Where the space appears |
|---|---|---|---|
| Top | `mt-2` | `pt-2` | Above |
| Bottom | `mb-2` | `pb-2` | Below |
| Start | `ms-2` | `ps-2` | Left in a left-to-right layout |
| End | `me-2` | `pe-2` | Right in a left-to-right layout |
| Horizontal | `mx-2` | `px-2` | Left and right |
| Vertical | `my-2` | `py-2` | Top and bottom |
| All sides | `m-2` | `p-2` | All four sides |

#### Default Bootstrap spacing scale

The number selects a preset size. The pixel equivalents below assume a root font size of 16 px. One `rem` equals the root element’s font size.

| Class | Top margin | Equivalent at 16 px |
|---|---:|---:|
| `mt-0` | 0 | 0 px |
| `mt-1` | 0.25rem | 4 px |
| `mt-2` | 0.5rem | 8 px |
| `mt-3` | 1rem | 16 px |
| `mt-4` | 1.5rem | 24 px |
| `mt-5` | 3rem | 48 px |

### 15 December — Evening checkpoint for 16 December

Tests 1–4 passed. Both EPUB registration methods worked. The API started after AUTO_CLOSE was disabled, but the cause of the earlier timeout remains unconfirmed.

**First priority tomorrow — frontend CSS and Bootstrap styling**

- [ ] Make catalogue titles easy to scan and give account forms clear labels, visible keyboard focus and consistent button spacing.
- [ ] Highlight due dates in My Loans and separate Read, Extend and Return. Keep reader controls and Save my place visible and easy to tap.
- [ ] Group librarian fields, distinguish file and URL registration, and show feedback beside the relevant form. Check Edit, Save changes and Cancel.
- [ ] Complete Test 6 on desktop, tablet and phone. Check tablet portrait and landscape, rotation, wrapping, reader controls and reopening a saved passage.

**Remaining functional checks**

- [ ] Test 5. Verify the latest BookEditor.jsx locally. Enter in Publication year should focus Save changes. A second press should save. Reopen after refreshing and check metadata. Verify Cancel and librarian-only access.
- [ ] Verify active loans, borrowers and due dates. Archive a book, check the public catalogue and restore it.
- [ ] Review registration feedback, the Clear button, password and duplicate-account messages, and the long NASA upload.
- [ ] Finish documentation, GitHub updates and the presentation.

## 16 December 2026 — Frontend styling and the archive workflow

The most useful test today was reopening *The Time Machine* after restoration. I could borrow it again without uploading the EPUB, continue from my saved passage and navigate in both directions. The original formatting was still visible. This checked the reader’s experience as well as the catalogue entry.

### Interface changes

- **Visitors.** Bootstrap loads before `index.css`. The dark green header now says “Your digital library for borrowing and reading e-books.” Search, Show all books and Clear sit together. Available books shows the count and results in one panel. Visitors see how to become eligible to borrow.
- **Members.** My Loans displays the active count once loaded. Due dates are highlighted. Return opens a question naming the book. Cancel leaves the loan active. Only Confirm return sends the request. Successful borrowing, extension and return messages disappear after five seconds.
- **Librarians.** Registration uses two columns on wider screens and stacks on small screens. The optional publication year uses the existing nullable Book.PublicationYear property. Library administration groups loan monitoring and archive actions. Edit sits beside each title on wider screens, with the expanded form spanning the row.
- **Verification.** Local builds completed without errors. Simulated frontend checks covered the loan count, notification timer, return confirmation and year validation, including blank, 1, 9999, 0, 10000 and a fractional value. A duplicate archive action disappeared after a page refresh. The two local JSX files contained only one instance of the control. The cause was not established.

### Agreed vocabulary from 14 December

| Interface text | Meaning |
|---|---|
| Move to archive | Hide an eligible title from the public catalogue while retaining its record and reading history. |
| View archive | Open the list of archived titles. |
| Archived books | Heading for that list. |
| Restore to catalogue | Make one or more archived titles available again. |
| Delete permanently | Irreversibly delete one archived title after explicit confirmation. |

These labels supersede earlier interface wording in this journal. Existing API paths such as `/api/librarian/removed-books` remain unchanged.

### Repeating the checks

Use a development database, a librarian account and a member account. Start the API and React client. Record the initial counts and book IDs. Use a book with a saved bookmark and no active loans for restoration. Reserve a separate disposable title for permanent deletion.

1. **Inspect active loans.** Sign in as librarian and choose View borrowed books. Compare the count with the rows, check the borrower, borrowed date and due date, and verify ascending due dates. Today the five rows covered three borrowers. The dates ran from 10 to 15 January 2027, each 30 days after borrowing.
2. **Archive.** Choose Move to archive, search by title for “time”, select *The Time Machine* by H. G. Wells and confirm. Open View archive. The Standard Ebooks edition appeared with ID prefix `7aadaefa` and an archive time of 16 December 2026 at 10:30. For an independent visibility check, search the public catalogue in a signed-out session before restoring. Record whether the title is absent.
3. **Restore.** Select only that edition and choose Restore to catalogue (1). Refresh the archive and catalogue. Sign in as the member who saved the bookmark, borrow the book again and choose Read → Continue from saved place. Compare the passage and formatting with the original and navigate both ways. This reading check passed.
4. **Check permanent deletion.** Use only a disposable archived title. First choose Delete permanently… and Cancel, then refresh to check that the title remains. To test deletion, reselect the disposable title, verify its ID and confirm. Today the application reported that *Archive Test* by Test Author (ID prefix `6e21fc35`) was permanently deleted. *The Harbour* remained archived. The cancellation result was not recorded separately. Create a fresh disposable title for a repeat run.

### SQL Server verification

In SSMS, select `ShelfAndSoundDb`, open New Query and run the following read-only query with F5. Substitute the corresponding titles when using new test data.

```sql
SELECT Id, Title, Author, ArchivedAt
FROM dbo.Books
WHERE Title IN ('Archive Test', 'The Harbour', 'The Time Machine');
```

The query returned two rows.

| Title | Observed result | Interpretation |
|---|---|---|
| The Time Machine | ID prefix 7AADAEFA, ArchivedAt NULL | The same title was restored to active status. |
| The Harbour | ID prefix 79E0AC25, ArchivedAt populated | The comparison title remained archived. |
| Archive Test | No matching row | The deleted title was absent from dbo.Books. |

The query checked only dbo.Books. It did not verify deletion of EPUB resources, chapters, bookmarks, past loans or expiry notices. For a repeat test, capture the full book and loan IDs before deletion so related rows can be checked afterwards.

### Next checks

- [ ] Test reader controls, rotation, text wrapping and bookmark recovery on a tablet, then check the phone layout.
- [ ] Register a book with a year and another without one. Reopen after refresh and compare the stored values. Complete Test 5 for Enter, Save changes, Cancel and librarian-only access.
- [ ] Record signed-out catalogue visibility while archived, multi-book restoration, cancellation and related-record cleanup using disposable data.
- [ ] Finish the registration feedback and large EPUB checks, then update the project documentation, GitHub and presentation.

## 16 December 2026 — Reader diagnosis and design decision

*Differential Geometry* opened after restarting the API. An earlier cancellation in GetBookmarkAsync did not establish the cause. An active loan may legitimately have no bookmark.

Repeated scrolling in *Hubble Focus* produced a SQL execution timeout in GetResourceAsync at line 114. The clustered primary key covers BookId and ResourcePath. The 262 resources total 67.96 MiB, including 176 PNG and JPEG files. A later breakpoint showed META-INF/container.xml with cancellation false. That observation does not identify the timed-out resource.

The package OEBPS/content.opf declares pre-paginated layout, landscape orientation and spreads in both orientations. It has 70 spine entries and the database has 71 XHTML resources. Only about 11 pages appeared accessible during the initial test. The cause remains open.

**Decision before implementation.** Use a React provider to inject a factory and a shared reader contract with separate fixed-layout and reflowable strategies. Keep server responsibilities in the existing ASP.NET Core container. See design §12.

**Next test.** Use Hubble to navigate beyond entry 11 to the last entry, go back, zoom, rotate and reopen a saved location. Compare with The Time Machine. If the timeout recurs, capture the failing resource URL, request duration and matching API log without pausing every request. Record the results before declaring either issue resolved.

### 16 December — Desktop reader results and tablet handoff

The React provider now injects the reader factory. The production build completed with a bundle-size warning. The fixed-layout strategy displayed the NASA cover and facing pages. The counter passed the previous stopping point and reached 70. At entries 20–21 the reader displayed 150% zoom. Returning to My Loans initially triggered a cancelled expiry-notice request. A guard now skips requests whose effect already ended during setup. The return and resume test then passed. The trigger for the original cancellation is unconfirmed.

The API stores the reading location. A separate browser preference records fixed-layout zoom for the current loan when Save my place succeeds. Reopening at the saved zoom passed. The centring adjustment scrolls horizontally to the middle of the enlarged spread. The Time Machine and Differential Geometry appeared to work on desktop. Their font controls now step to multiples of ten from old values such as 95% and 105%. Pressing the percentage resets text size to 100%.

**Performance remains open.** A synchronous resource lookup was tried after SQL timeouts. One run reached entry 70, then a later backward navigation timed out even with synchronous execution. A subsequent run appeared successful. The captured SQL batch inspected database metadata and did not identify the failing resource. Neither the debugger nor competing database activity was established as the cause. The synchronous lookup occupies a request thread and checks cancellation only before and after the query.

**Tablet update prepared.** Replace EpubReader.jsx and add reader.css beside it. The toolbar groups navigation and zoom separately and keeps Back to My Loans and Save my place together at tablet widths. Simulated control checks passed. Browser layout, touch and rotation are pending.

1. Run npm run build, then npm run dev. In Chrome device mode try 768 × 1024 and 1024 × 768. Repeat on a physical tablet when available.
2. Open Hubble Focus, reach 20–21, zoom to 150%, pan to both edges and rotate. Check that the same content stays accessible even if a spread becomes one page. Navigate both ways, save, exit and resume on the same device and loan.
3. Open The Time Machine. Try 90%, 100% and 110%, reset, scroll, rotate and save. Reopen at the same passage. Check a formula or illustration in Differential Geometry.
4. Confirm controls remain visible, the background stays still and no buttons overlap. Record any timeout separately with request path, timing and API log.

## 16 December 2026 — Tablet simulation and portrait correction

**What changed.** The fixed-layout reader now centres individual portrait pages and clips artwork to the page boundary. The reflowable reader retains the publisher’s paragraph styling and adapts line width to the screen. The two strategies use the factory injected by ReaderProvider. The [design document](Shelf_and_Sound_Design.md) describes the interface and dependencies in sections 12–13.

### Reproduce the tablet test

1. Run the API without resource breakpoints and start the React client. Open Chrome DevTools with F12 and toggle the device toolbar with Ctrl + Shift + M. Choose iPad Mini, refresh and sign in as a member with both books on loan.
2. Open *Hubble Focus*. Navigate to entry 42, select 175% zoom and save. Leave the book and continue from the saved place in the same browser and loan. Check that the toolbar displays 42 / 70 and 175%.
3. Rotate without closing the reader. Confirm that entry 42 remains visible alongside 43. Reset zoom by tapping the percentage and check the whole spread. Rotate back to portrait and compare the side margins.
4. Open *The Time Machine* at 100%. Compare the chapter opening in both orientations. Check text wrapping, the chapter heading, paragraph indentation and access to A−, A+, Save my place and Back to My Loans.

### Results and evidence

| Check | Observation |
|---|---|
| Hubble at 175% | [Portrait](screenshots/hubble-zoom-portrait.webp) showed 42 / 70. [Landscape](screenshots/hubble-zoom-landscape.webp) showed 42–43 / 70 and retained 175%. |
| Hubble at 100% | [Landscape](screenshots/hubble-landscape.webp) fitted the complete spread. After rotating back, the [initial portrait page](screenshots/hubble-portrait-offset.webp) had a large left margin and almost no right margin. |
| First adjustment | The page was centred, but [galaxy artwork crossed the right margin](screenshots/hubble-portrait-overflow.webp). |
| Second adjustment | Clipping the single-page frame produced even margins on the [final portrait view](screenshots/hubble-portrait.webp). |
| Reflowable text | Chapter I wrapped within the viewport in both screenshots below. The visible toolbar included font size, reset, saving and return controls. |

![The Time Machine at 100% in portrait](screenshots/time-machine-portrait.webp)

![The Time Machine at 100% in landscape](screenshots/time-machine-landscape.webp)

### Remaining checks before presentation

- [ ] Repeat landscape after the clipping change. At 175%, pan to both edges and verify the same passage after saving and reopening.
- [ ] Check physical tablet gestures and rotation when a device is available. Chrome simulation provided the screenshots. Differential Geometry was checked on desktop only.
- [ ] Rehearse forward and backward navigation without breakpoints. Record any recurrence of the SQL timeout separately from visual layout issues.
- [ ] Review GitHub and README setup instructions, finish slides and rehearse the live demonstration.

Keep the screenshots folder beside both Markdown files when copying them into the repository.
