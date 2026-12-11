namespace ShelfAndSound.Api.Services;

// Represents a borrowing request that conflicts with the member's loan history.
// The controller will translate this exception into an HTTP 409 Conflict response.
public class LoanConflictException : Exception
{
   // A stable value the frontend can recognize, such as "already_borrowed".
   public string Code { get; }

   // Set only when the member must wait until a specific time to borrow again.
   public DateTimeOffset? EligibleAgainAt { get; }

   public LoanConflictException(
      string code,
      string message,
      DateTimeOffset? eligibleAgainAt = null)
      : base(message)
   {
      Code = code;
      EligibleAgainAt = eligibleAgainAt;
   }
}