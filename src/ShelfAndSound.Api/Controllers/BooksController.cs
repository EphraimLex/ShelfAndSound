using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;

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
          // Return the three fields the catalogue needs.
          .Select(book => new { book.Id, book.Title, book.Author })
          .ToListAsync(cancellationToken);

      // An empty list is a successful catalogue response and becomes [] in JSON.
      return Ok(books);
   }
}