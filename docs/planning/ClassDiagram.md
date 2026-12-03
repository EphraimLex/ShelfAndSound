# Shelf & Sound — UML class diagram

Members and librarians are roles assigned through ASP.NET Core Identity. Each loan records one member borrowing one title.

```mermaid
classDiagram
    direction TB
    class ApplicationUser
    class Book {
        +Title
        +Author
        +ArchivedAt
    }
    class Chapter {
        +Ordinal
        +Heading
        +Body
    }
    class Loan {
        +BorrowedAt
        +DueAt
        +ExtendedAt
        +ReturnedAt
    }
    class ExpiryNotice {
        +ExpiredAt
        +EligibleAgainAt
    }
    ApplicationUser "1" -- "0..*" Loan : holds as member
    Book "1" -- "0..*" Loan : loan history
    Book "1" *-- "1..*" Chapter : contains in order
    Loan "1" -- "0..1" ExpiryNotice : triggers on expiry
    ReadingService ..> LendingService : checks active loan
    ReadingService ..> Chapter : retrieves text
    LendingService ..> Loan : borrows, extends and returns
    LendingService ..> ExpiryNotice : records expiry
    CollectionService ..> Book : searches and maintains
```

The reader checks the signed-in member’s loan for the requested book before returning chapter text. Returning or reaching the due time ends access. Loan history stays available when a book is archived.

## How to read the class diagram

Each box represents a class. The line between two boxes tells you how the classes relate.

| Symbol | UML meaning | Example from Shelf & Sound |
|---|---|---|
| Solid line | **Association** means that objects of the two classes are linked. | Each loan refers to the book being borrowed. |
| Dashed arrow | **Dependency** means the class at the tail uses the class at the arrowhead. | Follow the arrow from `ReadingService` to `LendingService`. The reader uses the lending service to check whether the member may read the book. |
| Solid line with a filled diamond ◆ | **Composition** is a whole–part relationship. The diamond marks the whole. | The diamond beside `Book` tells you that the book is the whole and its chapters are the parts. |

### What do the numbers and stars mean?

These markings are called **multiplicities**. Start at one class and read the marking beside the **other** class to see how many objects at that end can be linked to one object at your starting end.

| Marking | Meaning | Example |
|---|---|---|
| `1` | Exactly one | Each loan refers to exactly one book. |
| `0..1` | Zero or one | A loan can trigger at most one expiry notice. |
| `0..*` or `*` | Zero or more | A newly added book can have zero loans and accumulate many over time. |
| `1..*` | One or more | Each book contains at least one chapter. |

**Read the Book–Chapter line in both directions.** From `Book`, look beside `Chapter`: `1..*` means one book contains one or more chapters. From `Chapter`, look beside `Book`: `1` means each chapter belongs to exactly one book. The diamond answers “Which end is the whole?” and the numbers answer “How many?”
