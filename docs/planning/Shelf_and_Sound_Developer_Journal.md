# Shelf & Sound · A developer’s journal

**Ephraim Hakizimana · Days 1–4 · Updated 7 December 2026**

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

## Where to resume

Day 4’s four acceptance checks passed. Day 5 is planned for assigning roles and testing librarian-only access. A signed-in reader establishes identity. The next experiment asks whether that reader and a librarian receive the appropriate outcomes when they request the same protected operation.

For each future day, record the starting state, files changed, decisions and reasons, steps to reproduce, actual test results, and remaining work. Add the Git commit when available. That gives the next visit both a narrative to understand and a precise version of the code to run.
