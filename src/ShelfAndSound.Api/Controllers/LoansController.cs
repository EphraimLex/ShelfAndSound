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

   // ASP.NET Core supplies the LoanService registered in Program.cs.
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
      // Identify the borrower from the signed-in account.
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

         // Return the fields the React client needs for a newly created loan.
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
         // For a waiting-period conflict, include the date borrowing opens again.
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

      // A member with no active loans receives 200 OK with an empty list.
      return Ok(loans);
   }

   // GET /api/me/notices
   [HttpGet("~/api/me/notices")]
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   public async Task<IActionResult> GetMyExpiryNotices(
      CancellationToken cancellationToken)
   {
      // The sign-in cookie identifies whose notices to retrieve.
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      var notices = await loanService.GetExpiryNoticesAsync(
         memberId, cancellationToken);

      // A member with no expiry notices receives 200 OK with an empty list.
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

         // React displays this confirmation after a successful return.
         return Ok(new { message = "You have returned the book successfully." });
      }
      catch (KeyNotFoundException ex)
      {
         // Covers an unknown loan and a loan belonging to another member.
         return NotFound(new { code = "loan_not_found", message = ex.Message });
      }
      catch (LoanConflictException ex)
      {
         return Conflict(new { code = ex.Code, message = ex.Message });
      }
   }

   // GET /api/me/loans/{loanId}/chapters
   [HttpGet("{loanId:guid}/chapters")]
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   public async Task<IActionResult> GetChapters(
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
         // The service returns chapter numbers and titles in reading order.
         var chapters = await loanService.GetChaptersAsync(
            loanId, memberId, cancellationToken);

         return Ok(chapters);
      }
      catch (KeyNotFoundException ex)
      {
         return NotFound(new { code = "loan_not_found", message = ex.Message });
      }
      catch (LoanConflictException ex) when (ex.Code == "loan_not_active")
      {
         return StatusCode(StatusCodes.Status403Forbidden,
            new { code = ex.Code, message = ex.Message });
      }
   }

   // GET /api/me/loans/{loanId}/chapters/{chapterNumber}
   [HttpGet("{loanId:guid}/chapters/{chapterNumber:int:min(1)}")]
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   public async Task<IActionResult> GetChapter(
      Guid loanId,
      int chapterNumber,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         // The service checks the loan again when the reader opens a chapter.
         var chapter = await loanService.GetChapterAsync(
            loanId, chapterNumber, memberId, cancellationToken);

         if (chapter is null)
         {
            // The loan is active, but the book has no chapter with this number.
            return NotFound(new
            {
               code = "chapter_not_found",
               message = "This chapter could not be found."
            });
         }

         return Ok(chapter);
      }
      catch (KeyNotFoundException ex)
      {
         return NotFound(new { code = "loan_not_found", message = ex.Message });
      }
      catch (LoanConflictException ex) when (ex.Code == "loan_not_active")
      {
         return StatusCode(StatusCodes.Status403Forbidden,
            new { code = ex.Code, message = ex.Message });
      }
   }

   // POST /api/me/loans/{loanId}/extend
   [HttpPost("{loanId:guid}/extend")]
   public async Task<IActionResult> ExtendLoan(
      Guid loanId,
      CancellationToken cancellationToken)
   {
      // The URL identifies the loan. The sign-in cookie identifies the member.
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         // The service returns the revised due date and sets CanExtend to false.
         var updatedLoan = await loanService.ExtendAsync(
            loanId, memberId, cancellationToken);

         return Ok(updatedLoan);
      }
      catch (KeyNotFoundException ex)
      {
         // Also covers a loan belonging to another member.
         return NotFound(new { code = "loan_not_found", message = ex.Message });
      }
      catch (LoanConflictException ex)
      {
         // Explain whether the loan was returned, expired, or already extended.
         return Conflict(new { code = ex.Code, message = ex.Message });
      }
   }
}

// The client supplies the catalogue book ID when borrowing.
public record BorrowBookRequest(Guid BookId);