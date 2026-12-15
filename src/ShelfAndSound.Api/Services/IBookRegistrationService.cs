using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Coordinates the registration of digital books
// and the preparation of their reading resources.
public interface IBookRegistrationService
{
   // Registers a book and its original content,
   // preparing its resources for immediate reading.
   Task RegisterBookAsync(
      Book book,
      byte[] bookData,
      string format,
      CancellationToken cancellationToken);
}