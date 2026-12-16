namespace ShelfAndSound.Api.Models;

public class Book
{
   // EF Core recognizes Id as the primary key by convention.
   public Guid Id { get; set; }

   // The seed uses this key to recognize a sample book even after its title changes.
   // Books added by librarians leave this property null.
   public string? SeedKey { get; set; }

   // Code that creates a Book must supply both its title and its author.
   public required string Title { get; set; }
   public required string Author { get; set; }

   // Optional edition label entered by the librarian, for example "Second edition".
   public string? Edition { get; set; }

   [System.ComponentModel.DataAnnotations.MaxLength(256)]
   public string? Publisher { get; set; }

   public int? PublicationYear { get; set; }

   // Used for alphabetical browsing. For "M. A. Lind", enter "Lind".
   public string? AuthorSortName { get; set; }

   // Null means the book has not been archived.
   // Archiving keeps the book record available for loan history.
   public DateTimeOffset? ArchivedAt { get; set; }
}