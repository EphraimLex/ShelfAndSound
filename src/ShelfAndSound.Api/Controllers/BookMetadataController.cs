using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;

namespace ShelfAndSound.Api.Controllers;

// This controller allows librarians to retrieve and edit
// the catalogue information of an already registered book.
//
// Only descriptive information (metadata) can be modified.
// The original EPUB file, book ID, loan history and reading
// bookmarks remain unchanged.
//
// Authorization applies to all endpoints in this controller.
// Only authenticated users with the Librarian role have access.
//
// The route constraint {id:guid} requires a valid GUID as the book ID.
[ApiController]
[Authorize(Roles = "Librarian")]
[Route("api/books/{id:guid}")]
public sealed class BookMetadataController(
    ShelfAndSoundDbContext db) : ControllerBase
{
   // GET /api/books/{id}/metadata
   //
   // Retrieve the existing book information so that the librarian
   // can open an editing form with the current values already filled in.
   //
   // The CancellationToken allows the database operation to be
   // cancelled if the client disconnects or cancels the request.
   [HttpGet("metadata")]
   public async Task<IActionResult> Read(
       Guid id,
       CancellationToken token)
   {
      // This is a read-only operation.
      // AsNoTracking indicates that Entity Framework Core does not
      // need to track entities for subsequent modifications.
      var item = await db.Books
          .AsNoTracking()

          // Find the requested book and exclude archived books.
          .Where(b => b.Id == id && b.ArchivedAt == null)

          // Retrieve only the information required by the editing form.
          // The EPUB file and related loan records are not loaded.
          .Select(b => new
          {
             b.Id,
             b.Title,
             b.Author,
             b.AuthorSortName,
             b.Edition,
             b.Publisher,
             b.PublicationYear
          })

          // Return the matching record or null if no book is found.
          // The book ID is unique, so at most one record is expected.
          .SingleOrDefaultAsync(token);

      // HTTP 404 if the book does not exist or has been archived.
      if (item is null)
      {
         return NotFound(new
         {
            message = "This book is no longer in the catalogue."
         });
      }

      // HTTP 200 with the existing book information in JSON format.
      return Ok(item);
   }

   // PUT /api/books/{id}
   //
   // Update the catalogue information of an existing book.
   //
   // The book ID is obtained from the URL.
   // The updated information is obtained from the JSON request body.
   //
   // The [ApiController] attribute enables automatic model validation.
   // Invalid input normally produces an HTTP 400 response before
   // this method is executed.
   [HttpPut]
   public async Task<IActionResult> Update(
       Guid id,
       [FromBody] EditBookDetails input,
       CancellationToken token)
   {
      // Remove unnecessary spaces from the required fields.
      var title = input.Title.Trim();
      var author = input.Author.Trim();

      // Optional text fields are trimmed.
      // Empty or whitespace-only values are converted to null
      // so that missing information is stored consistently.
      var sortName = Optional(input.AuthorSortName);
      var edition = Optional(input.Edition);
      var publisher = Optional(input.Publisher);

      // Publication year is optional and may remain null.
      var year = input.PublicationYear;

      // ExecuteUpdateAsync generates and executes a SQL UPDATE
      // statement directly against the database.
      //
      // This avoids loading the complete Book entity into memory
      // before updating it. No separate SaveChangesAsync call is needed.
      //
      // The condition ensures that only an existing, active book
      // can be modified, even if it was archived after the librarian
      // opened the editing form.
      //
      // Only the six explicitly listed properties are updated.
      // The book ID, EPUB content, archive status, loans and bookmarks
      // are preserved.
      var count = await db.Books
          .Where(b => b.Id == id && b.ArchivedAt == null)
          .ExecuteUpdateAsync(setters => setters
              .SetProperty(b => b.Title, title)
              .SetProperty(b => b.Author, author)
              .SetProperty(b => b.AuthorSortName, sortName)
              .SetProperty(b => b.Edition, edition)
              .SetProperty(b => b.Publisher, publisher)
              .SetProperty(b => b.PublicationYear, year),
              token);

      // ExecuteUpdateAsync returns the number of affected rows.
      // Since the book ID is unique, the expected result is one.
      //
      // Zero affected rows means that the book does not exist
      // or is no longer active in the catalogue.
      if (count == 0)
      {
         return NotFound(new
         {
            message = "This book is no longer in the catalogue."
         });
      }

      // Return HTTP 200 with the updated catalogue information.
      // The React frontend can use this response to refresh the
      // displayed book details without reloading the entire catalogue.
      return Ok(new
      {
         id,
         title,
         author,
         authorSortName = sortName,
         edition,
         publisher,
         publicationYear = year
      });
   }

   // Helper method for normalising optional text fields.
   //
   // Examples:
   // "  Springer  " becomes "Springer".
   // "     " becomes null.
   // "" becomes null.
   // null remains null.
   //
   // This also allows the librarian to clear previously saved
   // optional information from the database.
   private static string? Optional(string? text) =>
       string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

// Data Transfer Object (DTO) containing the information that
// the librarian is permitted to modify.
//
// Using a separate DTO prevents the client from directly binding
// additional properties of the Book entity, such as its ID,
// archive status or other internal information.
//
// Data annotations define the validation rules for incoming requests.
public sealed class EditBookDetails
{
   // Every registered book must have a title.
   [Required]
   public string Title { get; set; } = "";

   // Every registered book must have an author.
   // An organisation, such as NASA, can also be the author.
   [Required]
   public string Author { get; set; } = "";

   // Optional name used for alphabetical sorting and browsing.
   // Example: "Doyle, Arthur Conan".
   public string? AuthorSortName { get; set; }

   // Optional description of the book's edition.
   // Examples: "First edition" or "Second edition".
   public string? Edition { get; set; }

   // Optional name of the publisher.
   // Examples: "Springer", "NASA" or "Standard Ebooks".
   // The maximum length corresponds to the database column size.
   [MaxLength(256)]
   public string? Publisher { get; set; }

   // Optional year in which the book was published.
   // If supplied, the year must be between 1 and 9999.
   [Range(1, 9999)]
   public int? PublicationYear { get; set; }
}