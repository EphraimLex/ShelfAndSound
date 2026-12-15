namespace ShelfAndSound.Api.Models;

// Represents an individual resource belonging to a book.
// The model is independent of the book format.
public class BookResource
{
   // Identifies the book that owns this resource.
   public Guid BookId { get; set; }

   // Original resource path within the book.
   // Example: EPUB/text/chapter-1.xhtml
   public required string ResourcePath { get; set; }

   // MIME type of the resource.
   // Examples: application/xhtml+xml, text/css, image/jpeg.
   public required string ContentType { get; set; }

   // Original resource content, preserved as binary data.
   public required byte[] Content { get; set; }
}