namespace ShelfAndSound.Api.Models;

public class Book
{
   // EF Core recognizes Id as the primary key by convention.
   public Guid Id { get; set; }

   // Code that creates a Book must supply both its title and its author.
   public required string Title { get; set; }
   public required string Author { get; set; }

   // Used for alphabetical browsing. For "M. A. Lind", enter "Lind".
   public string? AuthorSortName { get; set; }

   // Null means the book has not been archived.
   // Archiving keeps the book record available for loan history.
   public DateTimeOffset? ArchivedAt { get; set; }
}