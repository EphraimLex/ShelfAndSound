# Shelf & Sound

## Installation on Windows

### Prerequisites

- Git and the .NET 10 SDK
- Node.js 22.13 or later in the 22.x series, or Node.js 24.x, with npm
- SQL Server Express running as `localhost\SQLEXPRESS` and a Windows account that can create databases
- Visual Studio’s SQL Server Object Explorer or SQL Server Management Studio for the librarian account lookup

Use two PowerShell windows. The first runs the API and the second runs the React application. A new library starts empty. Have a trusted EPUB ready for the first loan.

### 1. Clone the repository

In the first PowerShell window, open the folder where you want to keep the project and run these commands.

```powershell
git clone https://github.com/EphraimLex/ShelfAndSound.git
Set-Location ShelfAndSound
```

The repository root contains `ShelfAndSound.slnx`. Keep this window open for the next two steps.

### 2. Build the solution

```powershell
dotnet restore ShelfAndSound.slnx
dotnet build ShelfAndSound.slnx
dotnet dev-certs https --trust
dotnet ef --version
```

If `dotnet ef` is missing, install the EF Core 10 command-line tool.

```powershell
dotnet tool install --global dotnet-ef --version "10.*"
```

### 3. Create the database and start the API

Start SQL Server Express. The commands below use Windows authentication and a separate database named `ShelfAndSoundDemo`. They override the database connection for this PowerShell session. The blank librarian setting prevents an account ID from another database from interfering with the first launch.

```powershell
$api = 'src/ShelfAndSound.Api'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=localhost\SQLEXPRESS;Database=ShelfAndSoundDemo;Trusted_Connection=True;TrustServerCertificate=True'
$env:DevelopmentAccounts__LibrarianUserId = ' '
dotnet ef database update --project $api --startup-project $api
dotnet run --project $api --launch-profile https
```

Open [the catalogue endpoint](https://localhost:7065/api/books). A new database should return an empty JSON array, `[]`. Leave the API running.

### 4. Start the web application

Open the second PowerShell window in the repository root, beside `ShelfAndSound.slnx`.

```powershell
Set-Location src/shelf-and-sound-web
npm ci
npm run dev
```

Open the **Local** URL printed by Vite. Vite forwards requests under `/api` to the ASP.NET Core API.

#### Open the project presentation

With Vite running, open [the presentation](http://localhost:5173/presentation/) in a second tab and keep [the library](http://localhost:5173/) open for the live demo. If Vite uses another port, append `/presentation/` to the **Local** URL from step 4.

Use the left and right arrow keys to change slides, **F** to toggle fullscreen and **N** to show or hide speaker notes.

You can also open [the HTML file](src/shelf-and-sound-web/public/presentation/index.html) directly from a local copy of the repository without starting the API, database or Vite.

### 5. Create a member and a librarian

Use **Become a member** to register two accounts with different email addresses. Keep one for borrowing and reserve the other for library management. Sign out before assigning the librarian role.

In SQL Server Object Explorer or SQL Server Management Studio, open a query against `ShelfAndSoundDemo`. Replace the example address with the email you registered for the librarian.

```sql
SELECT Id, Email
FROM dbo.AspNetUsers
WHERE Email = N'librarian@example.com';
```

Copy the returned `Id`. In the first PowerShell window, stop the API with **Ctrl+C**. Replace the placeholder below with the copied ID and restart the API.

```powershell
$env:DevelopmentAccounts__LibrarianUserId = '<registered-user-id>'
dotnet run --project $api --launch-profile https
```

Sign in with the librarian account. **Manage library** should appear. The role assignment remains in SQL Server. When starting from a new PowerShell session, repeat the connection settings in step 3 to use the same demo database.

### 6. Verify the first loan

1. As the librarian, register an EPUB you have permission to use. Supply the title and author, then upload the file or enter a direct HTTPS EPUB download link from `standardebooks.org`.
2. Sign out and sign in as the member. Select **Show all books**, borrow the title and open **My Loans**.
3. Select **Read**, move to a passage or photograph and select **Save my place**.
4. Return to **My Loans**, reopen the book and select **Continue from saved place**. Check that the reader returns to the saved location.
5. Extend the loan once and check that its due date advances by 30 days. Return the book and confirm that it leaves **My Loans** while remaining in the catalogue.

### Setup troubleshooting

| Symptom | What to check |
|---|---|
| SQL Server connection fails | Check the instance name, the SQL Server service and the Windows account’s database permissions. |
| The API cannot find the librarian | Use the blank override in step 3, then look up the account in the same database used by the API. |
| The catalogue is empty after a restart | Check the connection string. The demo uses `ShelfAndSoundDemo`. The development default is `ShelfAndSoundDb`. |
| The browser cannot load the catalogue | Check that the API responds on port 7065 and that the proxy target in `vite.config.js` matches it. |
| A book link returns HTML | Use the direct EPUB download link or download the book and upload the file. |

## Using Shelf & Sound

Shelf & Sound is a digital lending library for reading EPUB books in a browser. Visitors can search the catalogue without an account. Members can borrow books and save their place. Librarians maintain the collection and review active loans.

### Lending and archiving

- **Borrowing.** A loan lasts 30 days. A member can extend it once for another 30 days from the original due date. Different members can borrow the same edition at the same time.
- **Returning and expiry.** An early return allows immediate reborrowing. After expiry, the same member must wait one calendar month to borrow that title again.
- **Archiving.** An active loan prevents archiving. Archiving hides the edition while preserving its content and loan history. A librarian can restore it. Permanent deletion requires an archived book and confirmation, and removes its content and loan history.

### Reading controls

| Control | Reflowable EPUB | Fixed-layout EPUB |
|---|---|---|
| Previous and Next | Move one screen at a time. Scroll to adjust the view. | Turn pages or facing-page spreads. |
| First and Last | Jump to the beginning or end of the book. | Jump to the first or last page. |
| Go | Enter a section number. A section can span several screens. | Enter a page number. |
| Size | Resize the text. Lines wrap to fit the screen. | Zoom the entire page, including images. |

**Save my place** stores a location for the member and edition. A bookmark can follow the reader to another device. Fixed-layout zoom stays in the current browser.

## Application architecture

The React client uses Vite and Bootstrap. Selecting **Read** loads the reader through React lazy loading and Suspense. The reader factory selects a layout strategy from the EPUB metadata. epub.js displays the publication using its original resources.

The ASP.NET Core Web API uses dependency injection for lending, validation and storage services. Entity Framework Core maps the application and Identity data to SQL Server.

[Domain model and reading workflow](docs/CurrentArchitecture.md) · [UML symbol guide](docs/CurrentArchitecture.md#how-to-read-the-domain-diagram)

### Database design

The database contains 14 tables. Six store library data, seven support ASP.NET Core Identity and one tracks EF Core migrations.

| Tables | Design decision |
|---|---|
| `Books`, `BookEpubs`, `BookResources` | Store catalogue details separately from binary content. A search can return titles without retrieving an entire EPUB. Registration saves the edition, original file and extracted resources in one transaction. |
| `Loans`, `ExpiryNotices` | Each borrowing period has its own ID. Using that ID as the notice’s primary key allows at most one expiry notice per loan. |
| `ReadingBookmarks` | The combined member and book IDs identify one saved place per reader and edition, even across separate loans. |

[Catalogue diagram](docs/DatabaseDesign.md#1-catalogue-and-epub-storage) · [Lending diagram](docs/DatabaseDesign.md#2-lending-and-reading) · [Identity diagram](docs/DatabaseDesign.md#3-identity-and-role-membership)

### How to read the diagrams

The domain model uses UML. A filled diamond marks the owner of a part. The two diamonds beside `Book` represent separate relationships with the original file and the extracted resources. A plain line shows an association. Read the number beside the class you are counting. For example, each loan refers to `1` book, and a book can appear in `0..*` loans.

The database diagrams use crow’s foot notation. A circle means zero, a bar means one and a fork means many. Two bars mean exactly one. A circle and a fork mean zero or many. A solid line means the parent key forms part of the child’s primary key. A dashed line means the child has an independent primary key.

[Illustrated guide to circles, bars and forks](docs/DatabaseDesign.md#what-the-symbols-mean) · [Solid and dashed lines](docs/DatabaseDesign.md#why-some-lines-are-dashed)

### Authentication, authorization and roles

**Authentication** establishes who is signed in. ASP.NET Core Identity verifies the credentials and issues a sign-in cookie. The browser sends the cookie with subsequent requests.

**Authorization** determines what that account may do. The API checks roles and, for reading requests, verifies that the signed-in member owns the loan, has not returned the book and is still before the due time.

| Access level | Permissions |
|---|---|
| Visitor | Browse and search anonymously. Visitor is not a stored role. |
| Member | Borrow, extend and return personal loans. Read and save bookmarks through an active loan. |
| Librarian | Register books, edit metadata, view active loans and manage the archive. The development librarian also retains the Member role. |

For example, a librarian can see who borrowed a book. That permission alone does not grant access to the borrower’s saved place.

[Sign-in diagram, role assignments and access decisions](docs/AccessControl.md)

## Tests and quality checks

Run these checks from the repository root with the development servers stopped. The integration tests create and delete their own temporary databases on `localhost\SQLEXPRESS`. They cover loan expiry, reborrowing and concurrent renewal requests.

```powershell
dotnet test ShelfAndSound.slnx
Push-Location src/shelf-and-sound-web
npm run lint
npm run build
Pop-Location
```

## Author

Ephraim Hakizimana · Lexicon Malmö
