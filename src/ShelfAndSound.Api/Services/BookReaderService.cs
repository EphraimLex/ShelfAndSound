using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Coordinates authorised access to individual book resources.
public class BookReaderService : IBookReaderService
{
   private readonly ILoanService loanService;
   private readonly IBookResourceStorage resourceStorage;

   // Constructor injection keeps the service independent
   // of the concrete implementations.
   public BookReaderService(
      ILoanService loanService,
      IBookResourceStorage resourceStorage)
   {
      this.loanService = loanService;
      this.resourceStorage = resourceStorage;
   }

   // Retrieves an individual resource after verifying
   // that the member has an active loan.
   public async Task<BookResource?> GetResourceAsync(
      Guid loanId,
      string memberId,
      string resourcePath,
      CancellationToken cancellationToken)
   {
      ArgumentException.ThrowIfNullOrWhiteSpace(memberId);
      ArgumentException.ThrowIfNullOrWhiteSpace(resourcePath);

      // Verify ownership and active-loan eligibility.
      // Only the book identifier is retrieved.
      var bookId = await loanService.GetActiveLoanBookIdAsync(
         loanId,
         memberId,
         cancellationToken);

      // Retrieve only the requested resource.
      return await resourceStorage.GetResourceAsync(
         bookId,
         resourcePath,
         cancellationToken);
   }
}