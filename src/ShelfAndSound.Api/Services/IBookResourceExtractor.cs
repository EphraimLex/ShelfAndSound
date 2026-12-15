using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Defines the contract for extracting individual resources
// from a digital book while preserving its original content.
public interface IBookResourceExtractor
{
   // Determines whether this extractor supports the given format.
   bool Supports(string format);

   // Extracts the original resources belonging to a book.
   // Each resource retains its path, media type and binary content.
   IReadOnlyList<BookResource> Extract(
      Guid bookId,
      byte[] bookData);
}