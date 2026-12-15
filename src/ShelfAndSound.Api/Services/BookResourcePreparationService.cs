using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;

namespace ShelfAndSound.Api.Services;

// Coordinates the extraction and storage of resources
// from books already registered in the library.
public class BookResourcePreparationService
   : IBookResourcePreparationService
{
   private readonly IServiceScopeFactory scopeFactory;

   private readonly IEnumerable<IBookResourceExtractor> extractors;

   private readonly ILogger<BookResourcePreparationService> logger;

   public BookResourcePreparationService(
      IServiceScopeFactory scopeFactory,
      IEnumerable<IBookResourceExtractor> extractors,
      ILogger<BookResourcePreparationService> logger)
   {
      this.scopeFactory = scopeFactory;
      this.extractors = extractors;
      this.logger = logger;
   }

   // Prepares the resources of a single existing book.
   public async Task PrepareBookAsync(
      Guid bookId,
      CancellationToken cancellationToken)
   {
      // A separate scope ensures that database resources
      // are released after processing each book.
      await using var scope = scopeFactory.CreateAsyncScope();

      var dbContext = scope.ServiceProvider
         .GetRequiredService<ShelfAndSoundDbContext>();

      var storage = scope.ServiceProvider
         .GetRequiredService<IBookResourceStorage>();

      // Skip books that have already been processed.
      if (await storage.HasResourcesAsync(
         bookId, cancellationToken))
      {
         logger.LogInformation(
            "Book {BookId} already has resources. Skipping.",
            bookId);

         return;
      }

      // Select the extractor supporting the original format.
      // BookEpubs currently contains EPUB files only.
      var extractor = extractors.FirstOrDefault(
         item => item.Supports("epub"));

      if (extractor is null)
      {
         throw new InvalidOperationException(
            "No EPUB resource extractor is registered.");
      }

      logger.LogInformation(
         "Preparing resources for book {BookId}.",
         bookId);

      // Retrieve only the original file of the current book.
      var bookData = await dbContext.BookEpubs
         .AsNoTracking()
         .Where(epub => epub.BookId == bookId)
         .Select(epub => epub.EpubData)
         .SingleOrDefaultAsync(cancellationToken);

      if (bookData is null || bookData.Length == 0)
      {
         throw new InvalidDataException(
            $"No EPUB data was found for book {bookId}.");
      }

      cancellationToken.ThrowIfCancellationRequested();

      // Extract the original resources without changing
      // their content or internal directory structure.
      var resources = extractor.Extract(bookId, bookData);

      // Store the extracted resources through the interface.
      await storage.SaveResourcesAsync(
         bookId,
         resources,
         cancellationToken);

      logger.LogInformation(
         "Successfully stored {ResourceCount} resources " +
         "for book {BookId}.",
         resources.Count,
         bookId);
   }

   // Processes existing books sequentially to limit memory usage.
   public async Task PrepareAllBooksAsync(
      CancellationToken cancellationToken)
   {
      List<Guid> bookIds;

      await using (var scope = scopeFactory.CreateAsyncScope())
      {
         var dbContext = scope.ServiceProvider
            .GetRequiredService<ShelfAndSoundDbContext>();

         // Retrieve only book identifiers.
         // Do not load all EPUB files into memory.
         bookIds = await dbContext.BookEpubs
            .AsNoTracking()
            .OrderBy(epub => epub.BookId)
            .Select(epub => epub.BookId)
            .ToListAsync(cancellationToken);
      }

      logger.LogInformation(
         "Found {BookCount} EPUB books to check.",
         bookIds.Count);

      int failed = 0;

      foreach (var bookId in bookIds)
      {
         cancellationToken.ThrowIfCancellationRequested();

         try
         {
            await PrepareBookAsync(
               bookId,
               cancellationToken);
         }
         catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
         {
            throw;
         }
         catch (Exception ex)
         {
            // A problem with one book should not prevent
            // the remaining books from being processed.
            failed++;

            logger.LogError(
               ex,
               "Failed to prepare resources for book {BookId}.",
               bookId);
         }
      }

      logger.LogInformation(
         "Resource preparation finished. " +
         "Books checked: {Total}. Failed: {Failed}.",
         bookIds.Count,
         failed);

      if (failed > 0)
      {
         throw new InvalidOperationException(
            $"Resource preparation failed for {failed} book(s). " +
            "Check the log for details.");
      }
   }
}