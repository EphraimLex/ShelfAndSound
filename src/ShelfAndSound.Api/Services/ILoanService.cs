using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Defines the loan operations that LoansController can call.
public interface ILoanService
{
   /// <summary>
   /// Creates a 30-day loan for the signed-in member.
   /// A member can have only one active loan per title.
   /// </summary>
   /// <param name="bookId">The ID of the book selected from the catalogue.</param>
   /// <param name="memberId">The member ID from the signed-in account.</param>
   /// <param name="cancellationToken">Allows cancellation if the HTTP request is aborted.</param>
   /// <returns>The saved loan, including its due date.</returns>
   Task<Loan> BorrowAsync(
      Guid bookId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Lists the member's active loans for the My Loans view.
   /// A loan is active while its return date is empty and its due date is in the future.
   /// </summary>
   /// <param name="memberId">The member ID from the signed-in account.</param>
   /// <param name="cancellationToken">Allows cancellation if the HTTP request is aborted.</param>
   /// <returns>Active loans ordered by earliest due date, or an empty list.</returns>
   Task<List<ActiveLoanResponse>> GetActiveLoansAsync(
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Creates any missing expiry notices for this member and returns
   /// their notices ordered by the most recent expiry.
   /// </summary>
   Task<List<ExpiryNoticeResponse>> GetExpiryNoticesAsync(
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Returns an active loan belonging to the signed-in member.
   /// Records the return time so the loan remains in the member's history.
   /// </summary>
   /// <param name="loanId">The ID of the specific loan being returned.</param>
   /// <param name="memberId">The member ID from the signed-in account.</param>
   /// <param name="cancellationToken">Allows cancellation if the request is aborted.</param>
   Task ReturnAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Extends an active loan once by adding 30 days to its original due date.
   /// Returns the updated loan details for the My Loans view.
   /// </summary>
   Task<ActiveLoanResponse> ExtendAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Lists the chapters available through the member's active loan.
   /// </summary>
   Task<List<ChapterSummaryResponse>> GetChaptersAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Retrieves one chapter from the book covered by the member's active loan.
   /// </summary>
   Task<ChapterDetailResponse?> GetChapterAsync(
      Guid loanId,
      int chapterNumber,
      string memberId,
      CancellationToken cancellationToken);
}