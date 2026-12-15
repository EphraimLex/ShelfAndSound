namespace ShelfAndSound.Api.Models;

public class ReadingBookmark
{
   public required string MemberId { get; set; }
   public Guid BookId { get; set; }

   // EPUB: a location in the text that stays meaningful when the font size changes.
   // PDF: a page number and a position on that page.
   public required string Location { get; set; }
}