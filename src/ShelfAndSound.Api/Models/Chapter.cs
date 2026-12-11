namespace ShelfAndSound.Api.Models;

public class Chapter
{
   public Guid Id { get; set; }

   // Identifies the book this chapter belongs to.
   public Guid BookId { get; set; }

   // Reading order within this book, starting at 1.
   public int ChapterNumber { get; set; }

   public required string Title { get; set; }
   public required string Text { get; set; }
}