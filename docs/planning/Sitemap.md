# Shelf & Sound — Sitemap

## Visitor

The home page offers **Register** and **Sign in**. Registration creates a member account and leads to sign-in. After sign-in, members land on **My Loans** and librarians land on **Manage titles**.

## Member

Members can reach **My Loans** and **Borrow a book** from the main navigation.

```mermaid
flowchart TD
    Loans["My Loans"] -->|Borrow a book| Browse["Browse and filter titles"]
    Browse -->|Borrow a title| Borrowed["Loan confirmation"]
    Borrowed -->|Read now| Reader["Chapter reader"]
    Borrowed -->|Borrow another book| Browse
    Borrowed -->|View my loans| Loans
    Loans -->|Read an active loan| Reader
    Reader -->|Back to My Loans| Loans
    Loans -->|Return a title| Return["Return confirmation"]
    Return -->|Confirm or cancel| Loans
```

**My Loans** also shows due dates, expiry notices and the option to extend an eligible loan. In the **Chapter reader**, members can move between chapters of the borrowed book.

## Librarian

**Manage titles** is the librarian dashboard. From there, the librarian can add a title, edit a title and its ordered chapters, or open a removal confirmation. An active loan blocks removal.