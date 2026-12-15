using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShelfAndSound.Api.Services;

namespace ShelfAndSound.Api.Controllers;

[ApiController]
[Route("api/me/loans")]
[Authorize(Roles = "Member")]
public class LoansController : ControllerBase
{
   private readonly ILoanService loanService;

   public LoansController(ILoanService loanService)
   {
      this.loanService = loanService;
   }

   // POST /api/me/loans
   [HttpPost]
   public async Task<IActionResult> Borrow(
      BorrowBookRequest request,
      CancellationToken cancellationToken)
   {
      // The signed-in account identifies the borrower.
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      if (request.BookId == Guid.Empty)
      {
         ModelState.AddModelError(nameof(request.BookId), "A book ID is required.");
         return ValidationProblem(ModelState);
      }

      try
      {
         var loan = await loanService.BorrowAsync(
            request.BookId, memberId, cancellationToken);

         return StatusCode(StatusCodes.Status201Created, new
         {
            loanId = loan.Id,
            bookId = loan.BookId,
            title = loan.Book.Title,
            author = loan.Book.Author,
            borrowedAt = loan.BorrowedAt,
            dueAt = loan.DueAt,
            canExtend = true
         });
      }
      catch (KeyNotFoundException ex)
      {
         return NotFound(new { code = "book_unavailable", message = ex.Message });
      }
      catch (LoanConflictException ex)
      {
         // For a waiting-period conflict, React can display the eligibility date.
         return Conflict(new
         {
            code = ex.Code,
            message = ex.Message,
            eligibleAgainAt = ex.EligibleAgainAt
         });
      }
   }

   // GET /api/me/loans
   [HttpGet]
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   public async Task<IActionResult> GetMyLoans(CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      var loans = await loanService.GetActiveLoansAsync(memberId, cancellationToken);
      return Ok(loans);
   }

   // GET /api/me/notices
   [HttpGet("~/api/me/notices")]
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   public async Task<IActionResult> GetMyExpiryNotices(
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      var notices = await loanService.GetExpiryNoticesAsync(
         memberId, cancellationToken);

      return Ok(notices);
   }

   // POST /api/me/loans/{loanId}/return
   [HttpPost("{loanId:guid}/return")]
   public async Task<IActionResult> ReturnLoan(
      Guid loanId,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         await loanService.ReturnAsync(loanId, memberId, cancellationToken);
         return Ok(new { message = "You have returned the book successfully." });
      }
      catch (KeyNotFoundException ex)
      {
         return NotFound(new { code = "loan_not_found", message = ex.Message });
      }
      catch (LoanConflictException ex)
      {
         return Conflict(new { code = ex.Code, message = ex.Message });
      }
   }

   // POST /api/me/loans/{loanId}/extend
   [HttpPost("{loanId:guid}/extend")]
   public async Task<IActionResult> ExtendLoan(
      Guid loanId,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         var updatedLoan = await loanService.ExtendAsync(
            loanId, memberId, cancellationToken);

         return Ok(updatedLoan);
      }
      catch (KeyNotFoundException ex)
      {
         return NotFound(new { code = "loan_not_found", message = ex.Message });
      }
      catch (LoanConflictException ex)
      {
         return Conflict(new { code = ex.Code, message = ex.Message });
      }
   }
}

// A member borrows a catalogue edition by its book ID.
public record BorrowBookRequest(Guid BookId);