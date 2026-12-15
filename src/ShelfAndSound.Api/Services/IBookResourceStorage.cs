using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Defines the contract for storing and retrieving book resources.
// Implementations may use SQL Server, local files or cloud storage.
public interface IBookResourceStorage
{
   // Stores the resources extracted from a book.
   Task SaveResourcesAsync(
      Guid bookId,
      IReadOnlyList<BookResource> resources,
      CancellationToken cancellationToken);

   // Retrieves one individual resource using its original path.
   // Returns null when the resource does not exist.
   Task<BookResource?> GetResourceAsync(
      Guid bookId,
      string resourcePath,
      CancellationToken cancellationToken);

   // Checks whether resources have already been stored for a book
   // without loading their binary content.
   Task<bool> HasResourcesAsync(
      Guid bookId,
      CancellationToken cancellationToken);

   // Removes all extracted resources belonging to a book.
   Task DeleteResourcesAsync(
      Guid bookId,
      CancellationToken cancellationToken);
}