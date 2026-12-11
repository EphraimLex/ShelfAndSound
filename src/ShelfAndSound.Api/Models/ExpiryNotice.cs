using System.ComponentModel.DataAnnotations;

namespace ShelfAndSound.Api.Models;

public class ExpiryNotice
{
   // Each loan can have only one expiry notice.
   // Using LoanId as the primary key enforces this rule in SQL Server.
   [Key]
   public Guid LoanId { get; set; }

   public Loan Loan { get; set; } = null!;

   // The loan's due time, even if the notice is created several days later.
   public DateTimeOffset ExpiredAt { get; set; }

   // One calendar month after expiry, the member can borrow this title again.
   public DateTimeOffset EligibleAgainAt { get; set; }
}