namespace ShelfAndSound.Api.Models;

// Stores the complete EPUB that a member opens when reading this edition.
public class BookEpub
{
   // Links the EPUB to its catalogue edition.
   public Guid BookId { get; set; }

   // Holds the contents of the complete EPUB file for one book edition
   public required byte[] EpubData { get; set; }
}