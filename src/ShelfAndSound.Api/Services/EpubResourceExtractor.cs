using System.IO.Compression;
using Microsoft.AspNetCore.StaticFiles;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

// Extracts individual resources from an EPUB archive.
// Original content and internal directory structure are preserved.
public class EpubResourceExtractor : IBookResourceExtractor
{
   // Limit the size of an individual uncompressed resource.
   private const long MaxResourceBytes = 20 * 1024 * 1024;

   // Limit the total uncompressed size of the book.
   private const long MaxTotalBytes = 100 * 1024 * 1024;

   // Limit the number of entries in an EPUB archive.
   private const int MaxEntries = 5000;

   // Maximum length configured in the database.
   private const int MaxResourcePathLength = 440;

   private static readonly FileExtensionContentTypeProvider
      ContentTypeProvider = CreateContentTypeProvider();

   // Determines whether this extractor supports the book format.
   public bool Supports(string format)
   {
      return string.Equals(
                format, "epub", StringComparison.OrdinalIgnoreCase)
         || string.Equals(
                format, ".epub", StringComparison.OrdinalIgnoreCase)
         || string.Equals(
                format, "application/epub+zip",
                StringComparison.OrdinalIgnoreCase);
   }

   // Extracts the original resources from the EPUB archive.
   public IReadOnlyList<BookResource> Extract(
      Guid bookId,
      byte[] bookData)
   {
      ArgumentNullException.ThrowIfNull(bookData);

      if (bookId == Guid.Empty)
      {
         throw new ArgumentException(
            "A valid book ID is required.", nameof(bookId));
      }

      if (bookData.Length == 0)
      {
         throw new InvalidDataException(
            "The EPUB file is empty.");
      }

      var resources = new List<BookResource>();

      var resourcePaths = new HashSet<string>(
         StringComparer.Ordinal);

      using var stream = new MemoryStream(
         bookData, writable: false);

      using var archive = new ZipArchive(
         stream, ZipArchiveMode.Read);

      if (archive.Entries.Count > MaxEntries)
      {
         throw new InvalidDataException(
            "The EPUB contains too many entries.");
      }

      // Every valid EPUB must contain its container document.
      if (archive.GetEntry("META-INF/container.xml") is null)
      {
         throw new InvalidDataException(
            "The EPUB container document is missing.");
      }

      long totalBytes = 0;

      foreach (var entry in archive.Entries)
      {
         // Directories do not contain resource data.
         if (entry.FullName.EndsWith('/'))
         {
            continue;
         }

         var resourcePath = entry.FullName;

         ValidateResourcePath(resourcePath);

         // Prevent duplicate resource paths within the same book.
         if (!resourcePaths.Add(resourcePath))
         {
            throw new InvalidDataException(
               $"Duplicate EPUB resource: {resourcePath}");
         }

         if (entry.Length > MaxResourceBytes)
         {
            throw new InvalidDataException(
               $"The resource is too large: {resourcePath}");
         }

         if (entry.Length > MaxTotalBytes - totalBytes)
         {
            throw new InvalidDataException(
               "The uncompressed EPUB exceeds the size limit.");
         }

         // Read the original bytes without converting the
         // resource into plain text or modifying its contents.
         var content = ReadResource(entry);

         totalBytes += content.Length;

         var resource = new BookResource
         {
            BookId = bookId,
            ResourcePath = resourcePath,
            ContentType = GetContentType(resourcePath),
            Content = content
         };

         resources.Add(resource);
      }

      if (resources.Count == 0)
      {
         throw new InvalidDataException(
            "The EPUB contains no resources.");
      }

      return resources;
   }

   // Reads exactly the declared resource size and rejects
   // inconsistent or unexpectedly large archive entries.
   private static byte[] ReadResource(ZipArchiveEntry entry)
   {
      using var input = entry.Open();

      var content = new byte[checked((int)entry.Length)];

      try
      {
         input.ReadExactly(content);
      }
      catch (EndOfStreamException ex)
      {
         throw new InvalidDataException(
            $"Incomplete EPUB resource: {entry.FullName}", ex);
      }

      if (input.ReadByte() != -1)
      {
         throw new InvalidDataException(
            $"Unexpected resource size: {entry.FullName}");
      }

      return content;
   }

   // Ensures that resource paths are relative, unambiguous
   // and compatible with the database configuration.
   private static void ValidateResourcePath(string path)
   {
      if (string.IsNullOrWhiteSpace(path)
         || path.Length > MaxResourcePathLength
         || path.StartsWith('/')
         || path.Contains('\\')
         || path.Contains(':')
         || path.Any(char.IsControl))
      {
         throw new InvalidDataException(
            $"Invalid EPUB resource path: {path}");
      }

      foreach (var segment in path.Split('/'))
      {
         if (string.IsNullOrWhiteSpace(segment)
            || segment == "."
            || segment == ".."
            || segment.EndsWith(' '))
         {
            throw new InvalidDataException(
               $"Invalid EPUB resource path: {path}");
         }
      }
   }

   // Determines how the browser should interpret a resource.
   private static string GetContentType(string resourcePath)
   {
      if (resourcePath == "mimetype")
      {
         return "text/plain";
      }

      if (ContentTypeProvider.TryGetContentType(
         resourcePath, out var contentType))
      {
         return contentType;
      }

      // Preserve resources with unknown file extensions.
      return "application/octet-stream";
   }

   // Registers media types commonly used inside EPUB books.
   private static FileExtensionContentTypeProvider
      CreateContentTypeProvider()
   {
      var provider = new FileExtensionContentTypeProvider();

      provider.Mappings[".xhtml"] = "application/xhtml+xml";
      provider.Mappings[".opf"] = "application/oebps-package+xml";
      provider.Mappings[".ncx"] = "application/x-dtbncx+xml";
      provider.Mappings[".xml"] = "application/xml";
      provider.Mappings[".css"] = "text/css";
      provider.Mappings[".svg"] = "image/svg+xml";
      provider.Mappings[".woff"] = "font/woff";
      provider.Mappings[".woff2"] = "font/woff2";
      provider.Mappings[".ttf"] = "font/ttf";
      provider.Mappings[".otf"] = "font/otf";

      return provider;
   }
}