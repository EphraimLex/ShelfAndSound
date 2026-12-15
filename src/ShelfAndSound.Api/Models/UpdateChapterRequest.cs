using System.ComponentModel.DataAnnotations;

namespace ShelfAndSound.Api.Models;

public class UpdateChapterRequest
{
   [Required]
   public required string Title { get; set; }

   [Required]
   public required string Text { get; set; }

   // Reading order starts at 1.
   [Range(1, int.MaxValue)]
   public int ChapterNumber { get; set; }
}