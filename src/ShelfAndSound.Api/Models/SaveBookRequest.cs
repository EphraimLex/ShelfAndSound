using System.ComponentModel.DataAnnotations;

namespace ShelfAndSound.Api.Models;

public class SaveBookRequest
{
   [Required]
   public required string Title { get; set; }

   [Required]
   public required string Author { get; set; }
   public string? AuthorSortName { get; set; }
}