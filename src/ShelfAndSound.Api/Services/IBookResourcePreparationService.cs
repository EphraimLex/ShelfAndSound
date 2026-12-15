namespace ShelfAndSound.Api.Services;

// Defines the operations required to prepare existing
// digital books for individual resource retrieval.
public interface IBookResourcePreparationService
{
   // Prepares the resources of a single book.
   Task PrepareBookAsync(
      Guid bookId,
      CancellationToken cancellationToken);

   // Prepares all existing books that have
   // not yet been processed.
   Task PrepareAllBooksAsync(
      CancellationToken cancellationToken);
}