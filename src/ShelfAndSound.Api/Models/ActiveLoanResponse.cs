namespace ShelfAndSound.Api.Models;

// The details shown for one book in the member's My Loans view.
public record ActiveLoanResponse(
   Guid LoanId,
   Guid BookId,
   string Title,
   string Author,
   DateTimeOffset DueAt,
   bool CanExtend);