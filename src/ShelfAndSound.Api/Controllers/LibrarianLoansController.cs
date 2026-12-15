using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;

namespace ShelfAndSound.Api.Controllers;

[ApiController]
[Route("api/librarian/loans")]
[Authorize(Roles = "Librarian")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class LibrarianLoansController(
   ShelfAndSoundDbContext context,
   TimeProvider clock) : ControllerBase
{
   [HttpGet]
   public async Task<IActionResult> GetActiveLoans(CancellationToken cancellationToken)
   {
      var now = clock.GetUtcNow();

      // Match the active-loan rule in BooksController.ArchiveBook.
      // Keep one row per loan, even if a member's email is unavailable.
      var query = (
         from loan in context.Loans
         where loan.ReturnedAt == null && loan.DueAt > now
         join book in context.Books on loan.BookId equals book.Id
         join user in context.Users on loan.MemberId equals user.Id into readers
         from reader in readers.DefaultIfEmpty()
         orderby loan.DueAt, book.Title, loan.Id
         select new
         {
            LoanId = loan.Id,
            book.Title,
            book.Author,
            book.Edition,
            BorrowerEmail = reader == null ? null : reader.Email,
            loan.BorrowedAt,
            loan.DueAt
         });

      try
      {
         var loans = await query.ToListAsync(cancellationToken);
         return Ok(loans);
      }
      catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
      {
         // The request ended before the query completed.
         return new EmptyResult();
      }
   }
}
