using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;

namespace ShelfAndSound.Api.Controllers;

[ApiController]
[Route("api/librarian/removed-books")]
[Authorize(Roles = "Librarian")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class RemovedBooksController(
   ShelfAndSoundDbContext context, TimeProvider clock) : ControllerBase
{
   public record Selection(Guid Id, DateTimeOffset ArchivedAt);

   [HttpGet]
   public async Task<IActionResult> List(CancellationToken token)
   {
      try
      {
         var books = await context.Books.AsNoTracking()
            .Where(b => b.ArchivedAt != null)
            .OrderByDescending(b => b.ArchivedAt).ThenBy(b => b.Title).ThenBy(b => b.Id)
            .Select(b => new { b.Id, b.Title, b.Author, b.Edition, b.ArchivedAt })
            .ToListAsync(token);
         return Ok(books);
      }
      catch (OperationCanceledException) when (token.IsCancellationRequested)
      {
         return new EmptyResult();
      }
   }

   [HttpPost("restore")]
   [Consumes("application/json")]
   public async Task<IActionResult> Restore([FromBody] Selection[] selected, CancellationToken token)
   {
      if (selected.Length == 0 || selected.Any(s => s is null || s.Id == Guid.Empty)
         || selected.Select(s => s.Id).Distinct().Count() != selected.Length)
         return BadRequest(new { message = "Select one or more distinct books." });

      var versions = selected.ToDictionary(s => s.Id, s => s.ArchivedAt);
      var ids = versions.Keys.ToArray();
      await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
      var books = await context.Books
         .Where(b => b.ArchivedAt != null && ids.Contains(b.Id)).ToListAsync(token);
      if (books.Count != ids.Length || books.Any(b => b.ArchivedAt != versions[b.Id]))
         return Conflict(new { message = "The list changed. Refresh and select the books again." });

      foreach (var book in books) book.ArchivedAt = null;
      await context.SaveChangesAsync(token);
      await tx.CommitAsync(token);
      return Ok(new { restored = books.Count });
   }

   [HttpDelete("{id:guid}")]
   public async Task<IActionResult> DeletePermanently(
      Guid id, [FromQuery] DateTimeOffset archivedAt, CancellationToken token)
   {
      await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
      var book = await context.Books.SingleOrDefaultAsync(
         b => b.Id == id && b.ArchivedAt != null && b.ArchivedAt == archivedAt, token);
      if (book is null)
         return Conflict(new { message = "This entry changed. Refresh the removed books list." });

      var now = clock.GetUtcNow();
      var loans = context.Loans.Where(l => l.BookId == id);
      if (await loans.AnyAsync(l => l.ReturnedAt == null && l.DueAt > now, token))
         return Conflict(new { message = "This book still has an active loan." });

      await context.ReadingBookmarks.Where(b => b.BookId == id).ExecuteDeleteAsync(token);
      await context.BookEpubs.Where(e => e.BookId == id).ExecuteDeleteAsync(token);
      await context.Chapters.Where(c => c.BookId == id).ExecuteDeleteAsync(token);
      await context.ExpiryNotices.Where(n => loans.Any(l => l.Id == n.LoanId)).ExecuteDeleteAsync(token);
      await loans.ExecuteDeleteAsync(token);
      context.Books.Remove(book);
      await context.SaveChangesAsync(token);
      await tx.CommitAsync(token);
      return NoContent();
   }
}
