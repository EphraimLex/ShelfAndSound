using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace ShelfAndSound.Api.Models;

// Receives the catalogue details and EPUB source from the librarian's form.
public class SaveBookRequest : IValidatableObject
{
   [Required]
   public required string Title { get; set; }

   [Required]
   public required string Author { get; set; }

   public string? AuthorSortName { get; set; }

   // A label such as "Second edition", when supplied by the librarian.
   public string? Edition { get; set; }

   [MaxLength(256)]
   public string? Publisher { get; set; }

   // These names match the React form fields "file" and "sourceUrl".
   public IFormFile? File { get; set; }
   public string? SourceUrl { get; set; }

   public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
   {
      var hasFile = File is not null;
      var hasLink = !string.IsNullOrWhiteSpace(SourceUrl);

      // Both true means two sources were supplied; both false means none.
      if (hasFile == hasLink)
      {
         yield return new ValidationResult(
            "Choose one book source: upload an EPUB file or enter its download link.",
            new[] { nameof(File), nameof(SourceUrl) });

         yield break;
      }

      if (File is { Length: 0 })
      {
         yield return new ValidationResult(
            "The selected file is empty. Choose a complete EPUB file.",
            new[] { nameof(File) });
      }

      if (hasLink &&
          (!Uri.TryCreate(SourceUrl, UriKind.Absolute, out var uri) ||
           uri.Scheme != Uri.UriSchemeHttps))
      {
         yield return new ValidationResult(
            "Enter a full HTTPS download link for the EPUB.",
            new[] { nameof(SourceUrl) });
      }
   }
}