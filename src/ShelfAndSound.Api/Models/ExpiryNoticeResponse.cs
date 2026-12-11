namespace ShelfAndSound.Api.Models;

// Information shown to the member when a loan has expired.
public record ExpiryNoticeResponse(
   Guid LoanId,
   string Title,
   DateTimeOffset ExpiredAt,
   DateTimeOffset EligibleAgainAt);