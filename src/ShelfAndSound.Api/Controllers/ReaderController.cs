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
   private readonly IBookReaderService bookReaderService;

   // Constructor injection keeps the controller dependent
   // on service interfaces.
   public ReaderController(
      ILoanService loanService,
      IBookReaderService bookReaderService)
   {
      this.loanService = loanService;
      this.bookReaderService = bookReaderService;
   }

   // ---------------------------------------------------------
   // Individual book resources
   // ---------------------------------------------------------

   // GET /api/me/loans/{loanId}/resources/{resourcePath}
   //
   // Retrieves an individual resource while preserving
   // the original internal directory structure of the book.
   //
   // Examples:
   // META-INF/container.xml
   // epub/content.opf
   // epub/css/core.css
   // epub/images/cover.jpg
   // epub/text/chapter-1.xhtml
   [HttpGet("resources/{**resourcePath}")]
   public async Task<IActionResult> GetResource(
      Guid loanId,
      string? resourcePath,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(
         ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      if (string.IsNullOrWhiteSpace(resourcePath))
      {
         return BadRequest(new
         {
            code = "invalid_resource_path",
            message = "A book resource path is required."
         });
      }

      try
      {
         // The reading service verifies loan ownership
         // and active-loan eligibility before retrieval.
         var resource = await bookReaderService.GetResourceAsync(
            loanId,
            memberId,
            resourcePath,
            cancellationToken);

         if (resource is null)
         {
            return NotFound(new
            {
               code = "book_resource_not_found",
               message = "The requested book resource was not found."
            });
         }

         // Prevent browsers from guessing another media type.
         Response.Headers["X-Content-Type-Options"] = "nosniff";

         // Restrict active content when a resource
         // is opened directly in the browser.
         Response.Headers["Content-Security-Policy"] =
            "sandbox; default-src 'none'; " +
            "img-src 'self' data:; " +
            "style-src 'self' 'unsafe-inline'; " +
            "font-src 'self' data:;";

         // Return the original resource bytes and media type
         // without loading the complete EPUB file.
         return File(resource.Content, resource.ContentType);
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex)
         when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // ---------------------------------------------------------
   // Complete original book file
   // ---------------------------------------------------------

   // GET /api/me/loans/{loanId}/file
   //
   // Retained for compatibility with the existing reader
   // while individual resource delivery is being tested.
   [HttpGet("file")]
   public async Task<IActionResult> GetBookFile(
      Guid loanId,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(
         ClaimTypes.NameIdentifier);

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

         return File(
            content,
            contentType,
            enableRangeProcessing: true);
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex)
         when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // ---------------------------------------------------------
   // Reading bookmarks
   // ---------------------------------------------------------

   // GET /api/me/loans/{loanId}/bookmark
   [HttpGet("bookmark")]
   public async Task<IActionResult> GetBookmark(
      Guid loanId,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(
         ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         var location = await loanService.GetBookmarkAsync(
            loanId, memberId, cancellationToken);

         // A member opening this edition for the first time
         // has no saved place.
         return Ok(new { location });
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex)
         when (ex.Code == "loan_not_active")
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
      var memberId = User.FindFirstValue(
         ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         // The service gets the book ID from
         // the member's active loan.
         await loanService.SaveBookmarkAsync(
            loanId,
            memberId,
            request.Location,
            cancellationToken);

         return NoContent();
      }
      catch (KeyNotFoundException ex)
      {
         return LoanNotFound(ex);
      }
      catch (LoanConflictException ex)
         when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // ---------------------------------------------------------
   // Chapter retrieval
   // ---------------------------------------------------------

   // GET /api/me/loans/{loanId}/chapters
   [HttpGet("chapters")]
   public async Task<IActionResult> GetChapters(
      Guid loanId,
      CancellationToken cancellationToken)
   {
      var memberId = User.FindFirstValue(
         ClaimTypes.NameIdentifier);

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
      catch (LoanConflictException ex)
         when (ex.Code == "loan_not_active")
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
      var memberId = User.FindFirstValue(
         ClaimTypes.NameIdentifier);

      if (string.IsNullOrEmpty(memberId))
      {
         return Unauthorized();
      }

      try
      {
         var chapter = await loanService.GetChapterAsync(
            loanId,
            chapterNumber,
            memberId,
            cancellationToken);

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
      catch (LoanConflictException ex)
         when (ex.Code == "loan_not_active")
      {
         return LoanNotActive(ex);
      }
   }

   // ---------------------------------------------------------
   // Common error responses
   // ---------------------------------------------------------

   private IActionResult LoanNotFound(
      KeyNotFoundException exception)
   {
      return NotFound(new
      {
         code = "loan_not_found",
         message = exception.Message
      });
   }

   private IActionResult LoanNotActive(
      LoanConflictException exception)
   {
      return StatusCode(StatusCodes.Status403Forbidden, new
      {
         code = exception.Code,
         message = exception.Message
      });
   }
}

// ---------------------------------------------------------
// Bookmark request model
// ---------------------------------------------------------

// For an EPUB, Location holds the passage identifier
// supplied by epub.js.
public sealed class SaveBookmarkRequest
{
   [Required]
   public required string Location { get; set; }
}