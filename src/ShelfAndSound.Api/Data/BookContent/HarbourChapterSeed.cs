using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Data.BookContent;

public static class HarbourChapterSeed
{
   public static async Task InitializeAsync(ShelfAndSoundDbContext db)
   {
      var bookId = Guid.Parse("79e0ac25-4843-4c90-868c-c8a28166af7c");

      // This sample book was added through the catalogue in the local database.
      if (!await db.Books.AnyAsync(book => book.Id == bookId))
      {
         return;
      }

      var existingNumbers = await db.Chapters
         .Where(chapter => chapter.BookId == bookId)
         .Select(chapter => chapter.ChapterNumber)
         .ToListAsync();

      if (!existingNumbers.Contains(1))
      {
         db.Chapters.Add(new Chapter
         {
            Id = Guid.NewGuid(),
            BookId = bookId,
            ChapterNumber = 1,
            Title = "The Last Ferry",
            Text = "Mira reached the harbour just as the last ferry pulled away. " +
                   "On the empty bench lay a brass key with a paper tag. " +
                   "Someone had written her father's boat number on it."
         });
      }

      if (!existingNumbers.Contains(2))
      {
         db.Chapters.Add(new Chapter
         {
            Id = Guid.NewGuid(),
            BookId = bookId,
            ChapterNumber = 2,
            Title = "Below Deck",
            Text = "The key turned easily in the cabin door. Mira stepped below deck " +
                   "and found two cups on the table. One was still warm. " +
                   "From the far side of the harbour came the sound of familiar laughter."
         });
      }

      await db.SaveChangesAsync();
   }
}