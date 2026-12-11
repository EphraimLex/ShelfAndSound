using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Controllers;

[ApiController]
[Route("api/books")]
public class BooksController : ControllerBase
{
   private readonly ShelfAndSoundDbContext context;

   // ASP.NET Core supplies the context registered in Program.cs.
   public BooksController(ShelfAndSoundDbContext context)
   {
      this.context = context;
   }

   // Handles GET /api/books.
   [HttpGet]
   public async Task<IActionResult> GetBooks(CancellationToken cancellationToken)
   {
      var books = await context.Books
         .Where(book => book.ArchivedAt == null)
         .OrderBy(book => book.Title)
         .ThenBy(book => book.Id)
         .Select(book => new { book.Id, book.Title, book.Author })
         .ToListAsync(cancellationToken);

      return Ok(books);
   }

   // Handles GET /api/books/search.
   [HttpGet("search")]
   public async Task<IActionResult> SearchBooks(
      [FromQuery] string? term,
      [FromQuery] string? letter,
      [FromQuery] string? by,
      CancellationToken cancellationToken)
   {
      var books = context.Books.Where(book => book.ArchivedAt == null);

      if (!string.IsNullOrWhiteSpace(term))
      {
         // Text search matches any part of the title or displayed author name.
         var text = term.Trim();

         books = books.Where(book =>
            book.Title.Contains(text) || book.Author.Contains(text));
      }
      else if (!string.IsNullOrWhiteSpace(letter))
      {
         var initial = letter.Trim().ToUpperInvariant();

         if (initial.Length != 1 || !"ABCDEFGHIJKLMNOPQRSTUVWXYZÅÄÖ".Contains(initial))
            return BadRequest(new { message = "Choose one letter from A–Z, Å, Ä or Ö." });

         // Swedish collation keeps A, Å and Ä distinct and ignores case.
         const string swedishCollation = "Finnish_Swedish_100_CI_AS";

         if (by == "title")
         {
            books = books.Where(book =>
               EF.Functions.Collate(book.Title, swedishCollation).StartsWith(initial));
         }
         else if (by == "author")
         {
            books = books.Where(book =>
               book.AuthorSortName != null &&
               EF.Functions.Collate(book.AuthorSortName, swedishCollation).StartsWith(initial));
         }
         else
         {
            return BadRequest(new { message = "Choose title or author for letter browsing." });
         }
      }
      else
      {
         return Ok(Array.Empty<object>());
      }

      var results = await books
         .OrderBy(book => book.Title)
         .ThenBy(book => book.Id)
         .Select(book => new { book.Id, book.Title, book.Author })
         .ToListAsync(cancellationToken);

      return Ok(results);
   }


   // Handles POST /api/books. The API generates the new book's ID.
   [HttpPost]
   [Authorize(Roles = "Librarian")]
   public async Task<IActionResult> CreateBook(
      SaveBookRequest request,
      CancellationToken cancellationToken)
   {
      var book = new Book
      {
         Id = Guid.NewGuid(),
         Title = request.Title.Trim(),
         Author = request.Author.Trim(),
         AuthorSortName = request.AuthorSortName?.Trim()
      };

      context.Books.Add(book);
      await context.SaveChangesAsync(cancellationToken);

      return StatusCode(StatusCodes.Status201Created, new
      {
         book.Id,
         book.Title,
         book.Author,
         book.AuthorSortName
      });
   }

   // Handles PUT /api/books/{id}. The URL identifies the book to edit.
   [HttpPut("{id:guid}")]
   [Authorize(Roles = "Librarian")]
   public async Task<IActionResult> UpdateBook(
      Guid id,
      SaveBookRequest request,
      CancellationToken cancellationToken)
   {
      var book = await context.Books.SingleOrDefaultAsync(
         book => book.Id == id && book.ArchivedAt == null,
         cancellationToken);

      if (book is null)
         return NotFound();

      book.Title = request.Title.Trim();
      book.Author = request.Author.Trim();

      // Keep the existing sort name when the librarian omits it.
      if (request.AuthorSortName is not null)
      {
         book.AuthorSortName = request.AuthorSortName.Trim();
      }

      await context.SaveChangesAsync(cancellationToken);

      return Ok(new
      {
         message = "Book details saved.",
         book.Id,
         book.Title,
         book.Author,
         book.AuthorSortName
      });
   }

   // Handles DELETE /api/books/{id}. Archiving preserves the book for loan history.
   [HttpDelete("{id:guid}")]
   [Authorize(Roles = "Librarian")]
   public async Task<IActionResult> ArchiveBook(
      Guid id,
      CancellationToken cancellationToken)
   {
      var book = await context.Books.SingleOrDefaultAsync(
         book => book.Id == id && book.ArchivedAt == null,
         cancellationToken);

      if (book is null)
         return NotFound(new { message = "No active book was found with this ID." });

      book.ArchivedAt = DateTimeOffset.UtcNow;
      await context.SaveChangesAsync(cancellationToken);

      return Ok(new
      {
         message = "Book archived.",
         book.Id,
         book.Title,
         book.ArchivedAt
      });
   }
}