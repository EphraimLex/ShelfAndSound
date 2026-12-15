using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Defines the operations required to retrieve individual
// book resources for an authorised library member.
public interface IBookReaderService
{
   // Retrieves a requested resource after verifying that
   // the member has an active loan for the book.
   Task<BookResource?> GetResourceAsync(
      Guid loanId,
      string memberId,
      string resourcePath,
      CancellationToken cancellationToken);
}