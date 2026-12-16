using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Implements book resource storage using SQL Server
// through Entity Framework Core.
public class SqlBookResourceStorage : IBookResourceStorage
{
   private readonly ShelfAndSoundDbContext dbContext;

   // Limit the number of resources saved in each batch.
   // Particularly useful for heavily illustrated books.
   private const int BatchSize = 5;

   public SqlBookResourceStorage(
      ShelfAndSoundDbContext dbContext)
   {
      this.dbContext = dbContext;
   }

   // ---------------------------------------------------------
   // Store individual book resources
   // ---------------------------------------------------------

   public async Task SaveResourcesAsync(
      Guid bookId,
      IReadOnlyList<BookResource> resources,
      CancellationToken cancellationToken)
   {
      ArgumentNullException.ThrowIfNull(resources);

      if (bookId == Guid.Empty)
      {
         throw new ArgumentException(
            "A valid book ID is required.", nameof(bookId));
      }

      if (resources.Count == 0)
      {
         throw new ArgumentException(
            "At least one resource is required.",
            nameof(resources));
      }

      // Ensure that every resource belongs to the correct book.
      if (resources.Any(resource => resource.BookId != bookId))
      {
         throw new ArgumentException(
            "All resources must belong to the specified book.",
            nameof(resources));
      }

      // Prevent accidental duplication of existing resources.
      if (await HasResourcesAsync(bookId, cancellationToken))
      {
         throw new InvalidOperationException(
            "Resources already exist for this book.");
      }

      // During book registration, the registration service
      // already owns the database transaction.
      //
      // During independent resource preparation, this service
      // creates its own transaction.
      await using var transaction =
         dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(
               cancellationToken)
            : null;

      // Divide the resources into smaller batches.
      foreach (var batch in resources.Chunk(BatchSize))
      {
         cancellationToken.ThrowIfCancellationRequested();

         // Register the current batch for insertion.
         dbContext.BookResources.AddRange(batch);

         await dbContext.SaveChangesAsync(cancellationToken);

         // Stop tracking resources already saved.
         // This reduces Entity Framework tracking overhead.
         foreach (var resource in batch)
         {
            dbContext.Entry(resource).State =
               EntityState.Detached;
         }
      }

      // Commit only when this service created the transaction.
      // Otherwise, the calling service controls the transaction.
      if (transaction is not null)
      {
         await transaction.CommitAsync(cancellationToken);
      }

      // An uncommitted transaction created here is automatically
      // rolled back when disposed following an exception.
   }

   // ---------------------------------------------------------
   // Retrieve an individual book resource
   // ---------------------------------------------------------

   // ---------------------------------------------------------
   // Retrieve an individual book resource
   // ---------------------------------------------------------

   public Task<BookResource?> GetResourceAsync(
      Guid bookId,
      string resourcePath,
      CancellationToken cancellationToken)
   {
      ArgumentException.ThrowIfNullOrWhiteSpace(resourcePath);

      cancellationToken.ThrowIfCancellationRequested();

      // Use synchronous SQL execution to investigate performance
      // when retrieving large binary EPUB resources.
      var resource = dbContext.BookResources
         .AsNoTracking()
         .SingleOrDefault(resource =>
            resource.BookId == bookId &&
            resource.ResourcePath == resourcePath);

      cancellationToken.ThrowIfCancellationRequested();

      // Preserve the existing asynchronous interface contract.
      return Task.FromResult(resource);
   }

   // ---------------------------------------------------------
   // Check whether resources already exist
   // ---------------------------------------------------------

   public async Task<bool> HasResourcesAsync(
      Guid bookId,
      CancellationToken cancellationToken)
   {
      return await dbContext.BookResources
         .AnyAsync(
            resource => resource.BookId == bookId,
            cancellationToken);
   }

   // ---------------------------------------------------------
   // Delete extracted resources
   // ---------------------------------------------------------

   public async Task DeleteResourcesAsync(
      Guid bookId,
      CancellationToken cancellationToken)
   {
      await dbContext.BookResources
         .Where(resource => resource.BookId == bookId)
         .ExecuteDeleteAsync(cancellationToken);
   }
}