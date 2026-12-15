using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Coordinates the registration of digital books
// and prepares their resources for immediate reading.
public class BookRegistrationService : IBookRegistrationService
{
   private readonly ShelfAndSoundDbContext dbContext;

   private readonly IEnumerable<IBookResourceExtractor> extractors;

   private readonly IBookResourceStorage resourceStorage;

   private readonly ILogger<BookRegistrationService> logger;

   // Constructor injection provides the required dependencies.
   public BookRegistrationService(
      ShelfAndSoundDbContext dbContext,
      IEnumerable<IBookResourceExtractor> extractors,
      IBookResourceStorage resourceStorage,
      ILogger<BookRegistrationService> logger)
   {
      this.dbContext = dbContext;
      this.extractors = extractors;
      this.resourceStorage = resourceStorage;
      this.logger = logger;
   }

   // Registers a book and prepares its original resources.
   public async Task RegisterBookAsync(
      Book book,
      byte[] bookData,
      string format,
      CancellationToken cancellationToken)
   {
      ArgumentNullException.ThrowIfNull(book);
      ArgumentNullException.ThrowIfNull(bookData);
      ArgumentException.ThrowIfNullOrWhiteSpace(format);

      if (book.Id == Guid.Empty)
      {
         throw new ArgumentException(
            "A valid book ID is required.", nameof(book));
      }

      if (bookData.Length == 0)
      {
         throw new InvalidDataException(
            "The book file is empty.");
      }

      // Select the appropriate resource extractor
      // through its interface.
      var extractor = extractors.FirstOrDefault(
         item => item.Supports(format));

      if (extractor is null)
      {
         throw new NotSupportedException(
            $"The book format '{format}' is not supported.");
      }

      // Original file storage currently supports EPUB only.
      if (!string.Equals(
         format, "epub", StringComparison.OrdinalIgnoreCase))
      {
         throw new NotSupportedException(
            "Registration currently supports EPUB books only.");
      }

      cancellationToken.ThrowIfCancellationRequested();

      // Extract individual resources while preserving
      // their original content and directory structure.
      var resources = extractor.Extract(book.Id, bookData);

      // Preserve compatibility with existing chapter endpoints.
      var chapters = EpubChapterImporter.ReadChapters(
         book.Id, bookData);

      // Preserve the complete original EPUB.
      var epub = new BookEpub
      {
         BookId = book.Id,
         EpubData = bookData
      };

      cancellationToken.ThrowIfCancellationRequested();

      // Temporarily increase the SQL command timeout
      // for large illustrated books.
      var previousTimeout = dbContext.Database.GetCommandTimeout();

      dbContext.Database.SetCommandTimeout(120);

      try
      {
         // All database changes belong to one transaction.
         await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
               cancellationToken);

         var timer = System.Diagnostics.Stopwatch.StartNew();

         // 1. Save catalogue information.
         logger.LogInformation("Saving catalogue information.");

         dbContext.Books.Add(book);

         await dbContext.SaveChangesAsync(cancellationToken);

         logger.LogInformation(
            "Catalogue information saved in {ElapsedMs} ms.",
            timer.ElapsedMilliseconds);

         // 2. Save the original EPUB separately.
         timer.Restart();

         logger.LogInformation(
            "Saving original EPUB containing {Bytes} bytes.",
            bookData.Length);

         dbContext.BookEpubs.Add(epub);

         await dbContext.SaveChangesAsync(cancellationToken);

         logger.LogInformation(
            "Original EPUB saved in {ElapsedMs} ms.",
            timer.ElapsedMilliseconds);

         // 3. Save chapters in smaller batches.
         timer.Restart();

         logger.LogInformation(
            "Saving {ChapterCount} chapters.",
            chapters.Count);

         foreach (var batch in chapters.Chunk(5))
         {
            dbContext.Chapters.AddRange(batch);

            await dbContext.SaveChangesAsync(cancellationToken);
         }

         logger.LogInformation(
            "Chapters saved in {ElapsedMs} ms.",
            timer.ElapsedMilliseconds);

         // 4. Save individual book resources.
         timer.Restart();

         logger.LogInformation(
            "Saving {ResourceCount} resources.",
            resources.Count);

         await resourceStorage.SaveResourcesAsync(
            book.Id,
            resources,
            cancellationToken);

         logger.LogInformation(
            "Resources saved in {ElapsedMs} ms.",
            timer.ElapsedMilliseconds);

         // 5. Commit all database changes together.
         await transaction.CommitAsync(cancellationToken);

         logger.LogInformation(
            "Successfully registered book {BookId}, " +
            "with {ChapterCount} chapters and " +
            "{ResourceCount} resources.",
            book.Id,
            chapters.Count,
            resources.Count);
      }
      catch (Exception ex)
      {
         logger.LogError(
            ex,
            "Registration failed for book {BookId}. " +
            "Cancellation requested: {CancellationRequested}.",
            book.Id,
            cancellationToken.IsCancellationRequested);

         throw;
      }
      finally
      {
         // Restore the previous database command timeout.
         dbContext.Database.SetCommandTimeout(previousTimeout);
      }
   }
}