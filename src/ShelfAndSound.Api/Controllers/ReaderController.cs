using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShelfAndSound.Api.Services;

namespace ShelfAndSound.Api.Controllers;

[ApiController]
[Route("api/me/loans/{loanId:guid}")]
[Authorize(Roles = "Member")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ReaderController : ControllerBase
{
   private readonly ILoanService loanService;

   public ReaderController(ILoanService loanService)
   {
      this.loanService = loanService;
   }

   // GET /api/me/loans/{loanId}/file
   [HttpGet("file")]
   public async Task<IActionResult> GetBookFile(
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
         var file = await loanService.GetBookFileAsync(
            loanId, memberId, cancellationToken);

         if (file is null)
         {
            return NotFound(new
            {
               code = "book_file_not_found",
               message = "This book has no uploaded file."
            });
         }

         var (content, contentType) = file.Value;
         return File(content, contentType, enableRangeProcessing: true);
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex) when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // GET /api/me/loans/{loanId}/bookmark
   [HttpGet("bookmark")]
   public async Task<IActionResult> GetBookmark(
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
         var location = await loanService.GetBookmarkAsync(
            loanId, memberId, cancellationToken);

         // A member opening this edition for the first time has no saved place.
         return Ok(new { location });
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex) when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // PUT /api/me/loans/{loanId}/bookmark
   [HttpPut("bookmark")]
   public async Task<IActionResult> SaveBookmark(
      Guid loanId,
      [FromBody] SaveBookmarkRequest request,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         // The service gets the book ID from the member's active loan.
         await loanService.SaveBookmarkAsync(
            loanId, memberId, request.Location, cancellationToken);

         return NoContent();
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex) when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // GET /api/me/loans/{loanId}/chapters
   [HttpGet("chapters")]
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
         var chapters = await loanService.GetChaptersAsync(
            loanId, memberId, cancellationToken);

         return Ok(chapters);
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex) when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // GET /api/me/loans/{loanId}/chapters/{chapterNumber}
   [HttpGet("chapters/{chapterNumber:int:min(1)}")]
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
         var chapter = await loanService.GetChapterAsync(
            loanId, chapterNumber, memberId, cancellationToken);

         if (chapter is null)
         {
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
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex) when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   private IActionResult LoanNotFound(KeyNotFoundException exception)
   {
      return NotFound(new
      {
         code = "loan_not_found",
         message = exception.Message
      });
   }

   private IActionResult LoanNotActive(LoanConflictException exception)
   {
      return StatusCode(StatusCodes.Status403Forbidden, new
      {
         code = exception.Code,
         message = exception.Message
      });
   }
}

// For an EPUB, Location holds the passage identifier supplied by epub.js.
public sealed class SaveBookmarkRequest
{
   [Required]
   public required string Location { get; set; }
}