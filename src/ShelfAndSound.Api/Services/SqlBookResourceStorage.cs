using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Implements book resource storage using SQL Server
// through Entity Framework Core.
public class SqlBookResourceStorage : IBookResourceStorage
{
   private readonly ShelfAndSoundDbContext dbContext;

   // Constructor injection provides the database context.
   public SqlBookResourceStorage(
      ShelfAndSoundDbContext dbContext)
   {
      this.dbContext = dbContext;
   }

   // Stores all extracted resources belonging to a book.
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

      // Register all resources for insertion.
      dbContext.BookResources.AddRange(resources);

      // Save the resources in a single SaveChanges operation.
      await dbContext.SaveChangesAsync(cancellationToken);
   }

   // Retrieves one individual resource using its original path.
   // Only the requested resource is loaded into memory.
   public async Task<BookResource?> GetResourceAsync(
      Guid bookId,
      string resourcePath,
      CancellationToken cancellationToken)
   {
      ArgumentException.ThrowIfNullOrWhiteSpace(resourcePath);

      return await dbContext.BookResources
         .AsNoTracking()
         .SingleOrDefaultAsync(
            resource =>
               resource.BookId == bookId &&
               resource.ResourcePath == resourcePath,
            cancellationToken);
   }

   // Checks whether the book has stored resources.
   // Binary content is not retrieved.
   public async Task<bool> HasResourcesAsync(
      Guid bookId,
      CancellationToken cancellationToken)
   {
      return await dbContext.BookResources
         .AnyAsync(
            resource => resource.BookId == bookId,
            cancellationToken);
   }

   // Deletes all extracted resources belonging to a book.
   // The original EPUB remains unchanged.
   public async Task DeleteResourcesAsync(
      Guid bookId,
      CancellationToken cancellationToken)
   {
      await dbContext.BookResources
         .Where(resource => resource.BookId == bookId)
         .ExecuteDeleteAsync(cancellationToken);
   }
}