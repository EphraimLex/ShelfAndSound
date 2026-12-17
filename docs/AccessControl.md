# Authentication, authorization and roles

[Installation and account setup](../README.md) · [Database diagrams](DatabaseDesign.md) · [Reading workflow](CurrentArchitecture.md)

**Authentication** answers “Who is making this request?” ASP.NET Core Identity verifies the credentials and establishes the signed-in identity. **Authorization** answers “May this user perform this operation?” The API checks roles and, for personal reading requests, ownership and loan status.

## What each user can do

| Operation | Visitor | Member | Librarian |
|---|---|---|---|
| Browse and search the catalogue | Yes | Yes | Yes |
| Borrow, extend or return a personal loan | Sign in first | Yes, subject to loan rules | Requires the Member role |
| Read or save a bookmark | Sign in first | Own active loan only | Requires the Member role and a personal active loan |
| Register books or edit metadata | No | No | Yes |
| View all active loans and borrowers | No | No | Yes |
| Archive, restore or permanently delete books | No | No | Yes, subject to archive rules |

A visitor is an anonymous user. Only **Member** and **Librarian** are stored roles. The development librarian retains the Member role. React shows the librarian management view for this account, so use a separate member account to demonstrate borrowing. Seeing another person’s loan in the management list gives no permission to read through that loan.

## How accounts acquire roles

1. At startup, `IdentityRoleSetup` creates the Member and Librarian roles if missing.
2. **Become a member** sends a registration request to `POST /api/auth/register`. Identity requires a unique email and stores a password hash. `MemberUserStore` links the new account to Member in the same database transaction. The registration form cannot grant librarian privileges.
3. In Development, the API reads `DevelopmentAccounts:LibrarianUserId`. If configured, it finds that registered user and adds Librarian as a second role. See [installation step 4](../README.md#4-create-a-development-librarian).
4. Sign out and sign in again after a role change so the new sign-in cookie includes the updated roles.

## How sign-in works

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as ASP.NET Core Identity
    participant D as SQL Server
    B->>A: POST /api/auth/login?useCookies=true
    A->>D: Look up account and sign-in data
    D-->>A: Account record
    A->>A: Verify password
    alt Successful sign-in
        A-->>B: Set sign-in cookie
        B->>A: GET /api/auth/manage/info with cookie
        A-->>B: Account information
    else Invalid credentials
        A-->>B: Sign-in denied
    end
```

The browser sends the cookie with subsequent same-origin requests. On page load, React checks `/api/auth/manage/info` to restore the account view. It checks `/api/librarian/access` to decide whether to display management tools. The API independently enforces permissions on each protected endpoint. Signing out calls `POST /api/auth/logout`, which uses `SignInManager.SignOutAsync()`.

## How the API decides whether to serve a book

In `Program.cs`, authentication runs before authorization. The reader controller requires `[Authorize(Roles = "Member")]`. It obtains the member ID from the authenticated user’s `ClaimTypes.NameIdentifier` claim. A claim is a statement about a user, such as the account ID. The browser supplies the loan ID in the route.

```mermaid
flowchart TD
    A["Request a book resource"] --> B{"Signed in?"}
    B -->|No| C["401 · Sign in required"]
    B -->|Yes| D{"Member role?"}
    D -->|No| E["403 · Role required"]
    D -->|Yes| F{"Loan belongs to this user?"}
    F -->|No| G["404 · Loan unavailable"]
    F -->|Yes| H{"Unreturned and before due time?"}
    H -->|No| I["403 · Loan inactive"]
    H -->|Yes| J["Fetch the requested resource for the loan’s book"]
```

The diagram shows the access decision. The service first queries for a matching active loan and checks ownership separately if that query finds none. Even after authorization succeeds, a missing resource can return 404.

The service applies this condition in `LoanService.ActiveLoansForMember`.

```csharp
loan.MemberId == memberId &&
loan.ReturnedAt == null &&
loan.DueAt > now
```

At the exact due time the final condition becomes false. A return also ends access immediately for subsequent requests. A bookmark preserves a reading location and grants no access by itself.

## Demonstration with two accounts

Use the same browser session for each request and open the Network panel to inspect response codes. Use separate browser profiles if you want to keep both accounts signed in simultaneously.

| Action | Expected result |
|---|---|
| While signed out, load `GET /api/books` | 200 and a catalogue list, possibly empty |
| While signed out, request `GET /api/librarian/access` | 401 because there is no authenticated user |
| Sign in as a member without the Librarian role and repeat the access check | 403 because the account lacks the required role |
| Sign in as the development librarian and repeat the access check | 200 and an access confirmation |
| As a member, borrow a book and open it | The reader requests resources under the member’s active loan |
| Return the book and repeat the same bookmark GET request under the returned loan | 403 with `loan_not_active` |

To check stored assignments, run this read-only query locally. It lists roles without displaying passwords, password hashes, email addresses or cookie values.

```sql
SELECT ur.UserId, r.Name AS RoleName
FROM dbo.AspNetUserRoles AS ur
JOIN dbo.AspNetRoles AS r ON r.Id = ur.RoleId
ORDER BY ur.UserId, r.Name;
```
