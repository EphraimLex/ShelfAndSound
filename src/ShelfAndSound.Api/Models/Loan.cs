using Microsoft.AspNetCore.Identity;

namespace ShelfAndSound.Api.Models;

public class Loan
{
   public Guid Id { get; set; }

   // The catalogue book and the member who borrowed it.
   public Guid BookId { get; set; }
   public Book Book { get; set; } = null!;

   public required string MemberId { get; set; }
   public IdentityUser Member { get; set; } = null!;

   public DateTimeOffset BorrowedAt { get; set; }
   public DateTimeOffset DueAt { get; set; }

   // Null until the member uses the loan's one permitted extension.
   public DateTimeOffset? ExtendedAt { get; set; }

   // Set this when the member returns the book. Keep the row for loan history.
   public DateTimeOffset? ReturnedAt { get; set; }
}