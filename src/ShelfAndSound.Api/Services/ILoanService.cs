using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Defines the operations used by LoansController and ReaderController.
public interface ILoanService
{
   /// <summary>
   /// Creates a 30-day loan for the signed-in member.
   /// A member can have only one active loan per title.
   /// </summary>
   Task<Loan> BorrowAsync(
      Guid bookId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Lists the member's active loans, ordered by earliest due date.
   /// </summary>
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
   /// Records the return time for an active loan belonging to the member.
   /// The loan remains in the member's history.
   /// </summary>
   Task ReturnAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Extends an active loan once by adding 30 days to its original due date.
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

   /// <summary>
   /// Retrieves the original file for the book covered by the member's
   /// active loan. Returns null if the edition has no stored file.
   /// </summary>
   Task<(byte[] Content, string ContentType)?> GetBookFileAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Retrieves the member's saved reading location for the edition
   /// covered by this active loan. Returns null if there is no bookmark.
   /// </summary>
   Task<string?> GetBookmarkAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken);

   /// <summary>
   /// Saves the location chosen by the member for this loan's book edition.
   /// Saving again replaces the previous location for the same edition.
   /// </summary>
   Task SaveBookmarkAsync(
      Guid loanId,
      string memberId,
      string location,
      CancellationToken cancellationToken);

   /// <summary>
   /// Verifies that the specified loan belongs to the member
   /// and is still active.
   ///
   /// Returns the corresponding book identifier so that
   /// authorised services can retrieve book resources.
   /// </summary>
   Task<Guid> GetActiveLoanBookIdAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken);
}