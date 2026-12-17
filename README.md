# Shelf & Sound

## Installation on Windows

### Prerequisites

- Git and the .NET 10 SDK
- Node.js 22.13 or later in the 22.x series, or Node.js 24.x, with npm
- SQL Server Express running as `localhost\SQLEXPRESS`, with permission to create databases using Windows authentication
- Visual Studio’s SQL Server Object Explorer or SQL Server Management Studio to look up the librarian account

Use two PowerShell windows. The first runs the API and the second runs the web application. Have a trusted EPUB ready to populate the empty catalogue.

### 1. Clone the repository

Open PowerShell in a folder where you want to keep the project.

```powershell
git clone https://github.com/EphraimLex/ShelfAndSound.git
Set-Location ShelfAndSound
```

Run the next step from the folder containing `ShelfAndSound.slnx`.

### 2. Create the database and start the API

Run these commands in the first PowerShell terminal. Stop any previous API instance using port 7065.

Use a fresh development database for a first run. Confirm that SQL Server Express is running. The API reads `ConnectionStrings:DefaultConnection` from its configuration. The following PowerShell example uses a separate database named ShelfAndSoundDemo and applies only to the current terminal.

```powershell
$api = 'src/ShelfAndSound.Api'
# Ignore a development librarian ID from another database during initial setup.
$env:DevelopmentAccounts__LibrarianUserId = ' '
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=localhost\SQLEXPRESS;Database=ShelfAndSoundDemo;Trusted_Connection=True;TrustServerCertificate=True'
dotnet restore ShelfAndSound.slnx
dotnet build ShelfAndSound.slnx
dotnet dev-certs https --trust
dotnet ef --version
```

If the EF command is missing, install the matching major version with `dotnet tool install --global dotnet-ef --version "10.*"`. Use the same terminal for the migration and API commands so they target the same database.

```powershell
dotnet ef database update --project $api --startup-project $api
dotnet run --project $api --launch-profile https
```

The API creates the Member and Librarian roles at startup. Verify that [the catalogue endpoint](https://localhost:7065/api/books) returns JSON. An empty array is valid for a new library.

### 3. Start the React client

Open a second PowerShell terminal at the repository root.

```powershell
Set-Location src/shelf-and-sound-web
npm ci
npm run dev
```

Open the Local URL printed by Vite. Its development proxy forwards `/api` requests to `https://localhost:7065`. If your API uses another port, update the proxy target in `vite.config.js`.

### 4. Create a development librarian

1. Use **Become a member** to register two separate test accounts. Sign out between registrations if necessary. Reserve one account for the librarian and sign out before assigning the role.
2. In your SQL query window, select `ShelfAndSoundDemo`. Substitute the librarian’s registered email in this read-only query.

```sql
SELECT Id, Email
FROM dbo.AspNetUsers
WHERE Email = N'librarian@example.com';
```

3. Stop the API with Ctrl+C. In the first terminal, substitute the returned ID below, then restart the API.

```powershell
$env:DevelopmentAccounts__LibrarianUserId = '<registered-user-id>'
dotnet run --project $api --launch-profile https
```

4. Sign in again to receive the updated role. The PowerShell variable lasts for this terminal session. The role assignment stays in the database. Closing the terminal also clears the database override. Repeat the connection settings in step 2 to return to the same database.

### 5. Verify the installation

- As librarian, register an EPUB you have permission to use. Enter its title and author. Choose a local EPUB or a direct HTTPS EPUB link from standardebooks.org. A book information page is not a download link.
- Sign in as the member, choose **Show all books**, borrow the title and open **My Loans**. Select **Read**, move to another passage and choose **Save my place**.
- Go back, reopen the book and choose **Continue from saved place**. Check the passage, extend the loan once and verify the due date. Cancel a return and confirm the loan is still listed. Then confirm the return and check that the title leaves **My Loans**.
- After all loans for the title end, sign in as librarian. Archive it, verify that it disappears from the catalogue and restore it without uploading the file again.

## Features

Shelf & Sound is a digital lending library for borrowing and reading EPUB books in a browser.

| Role | Workflow |
|---|---|
| Visitor | Search by title or author, browse by first letter or show all available books. |
| Member | Borrow for 30 days, extend once by 30 days from the original due date, read, save a place and confirm or cancel a return. |
| Librarian | Import an EPUB from a file or a direct Standard Ebooks link, edit catalogue metadata, review active loans and manage archived books. |

Returning a book early allows immediate reborrowing. After expiry, the same member must wait one calendar month to borrow that title again.

**Move to archive** hides a book while preserving its content and reading history. An active loan blocks archiving. **View archive** lets a librarian select books and choose **Restore to catalogue**. **Delete permanently** applies to one archived book after confirmation and cannot be undone.

## Architecture

The React client uses Vite, Bootstrap and epub.js. The ASP.NET Core API uses Identity, Entity Framework Core and SQL Server. Constructor injection supplies server services. In React, `ReaderProvider` supplies the reader factory through context. It selects a fresh reader session from the EPUB package metadata.

React loads the reader through `lazy` and `Suspense` when a member selects **Read**. Visitors can browse the catalogue without downloading the EPUB reader.

SQL Server stores catalogue metadata in `Books`, the original EPUB in `BookEpubs` and individual files in `BookResources`. Registration validates the reading order and saves the book, EPUB and resources in one transaction. `Loans`, `ExpiryNotices` and `ReadingBookmarks` hold member activity. ASP.NET Core Identity manages users and roles in seven tables.

### Database design

The database has six library tables, seven ASP.NET Core Identity tables and one EF Core migration tracking table. A loan records one borrowing period. A bookmark belongs to a member and a book, so the member can resume the same edition after borrowing it again.

- [Domain model, UML symbols and reading workflow](docs/CurrentArchitecture.md)
- [SQL Server diagrams, keys and relationships](docs/DatabaseDesign.md)

### Authentication, authorization and roles

ASP.NET Core Identity authenticates the user and issues a sign-in cookie. The API checks roles for protected operations. Visitors can search without signing in. Members can manage their own loans. Librarians can manage the collection and view active loans. To read a book, the signed-in member must own an active loan for that book.

[Follow a sign-in, compare permissions and test access decisions](docs/AccessControl.md)

### Reading controls

| Layout | Example | Reading controls |
|---|---|---|
| Reflowable | The Time Machine | Scroll or move one screen at a time. Change text size or jump to a section. |
| Fixed layout | Hubble Focus | Jump to a page, turn pages, zoom or view facing pages when space permits. |

Use **First** and **Last** to jump to either end. Enter a number and press **Go** to navigate directly. Section numbers follow the EPUB reading order and can span several screens.

The browser normally requests original EPUB resources as needed. The API checks loan access and stores the member’s reading location for each book. Fixed-layout zoom is kept in the current browser for that loan. The bookmark can therefore follow the member to another device while the zoom may differ.

## Automated tests and frontend checks

Stop both development servers with Ctrl+C. Run the following in a fresh PowerShell terminal at the repository root. The integration tests use a local SQLEXPRESS instance and create and delete their own uniquely named test databases. The test account needs permission to perform those operations. The frontend build runs separately from the .NET solution.

```powershell
dotnet test ShelfAndSound.slnx
Push-Location src/shelf-and-sound-web
npm ci
npm run build
npm run lint
Pop-Location
```

## Troubleshooting

| Symptom | What to check |
|---|---|
| The API cannot connect to SQL Server | Verify the SQLEXPRESS service is running and that the Windows account can create the demo database. |
| The development librarian cannot be found | Reapply the environment settings from step 2 and use the ID from the same demo database in step 4. |
| Books disappear after restarting | Reapply the demo connection string in the API terminal. The default development database is `ShelfAndSoundDb`. |
| The catalogue request fails | Check the API URL in step 2 and the proxy target in `vite.config.js`. |
| A link returns an HTML page | Download the EPUB locally and use the file upload option. |

## Author

Ephraim Hakizimana · Lexicon Malmö
