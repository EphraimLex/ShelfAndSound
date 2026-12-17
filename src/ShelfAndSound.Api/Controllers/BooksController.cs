using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;
using ShelfAndSound.Api.Services;

namespace ShelfAndSound.Api.Controllers;

[ApiController]
[Route("api/books")]
public class BooksController : ControllerBase
{
   private const int MaxEpubBytes = 100 * 1024 * 1024;
   private readonly ShelfAndSoundDbContext context;
   private readonly IBookRegistrationService registrationService;

   public BooksController(
      ShelfAndSoundDbContext context,
      IBookRegistrationService registrationService)
   {
      this.context = context;
      this.registrationService = registrationService;
   }

   // GET /api/books
   // Return catalogue details without loading the EPUB files.
   [HttpGet]
   public async Task<IActionResult> GetBooks(CancellationToken cancellationToken)
   {
      var books = context.Books.Where(book => book.ArchivedAt == null);
      return await CatalogueResults(books, cancellationToken);
   }

   // GET /api/books/search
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
         var text = term.Trim();

         books = books.Where(book =>
            book.Title.Contains(text) || book.Author.Contains(text));
      }
      else if (!string.IsNullOrWhiteSpace(letter))
      {
         var initial = letter.Trim().ToUpperInvariant();

         if (initial.Length != 1 || !"ABCDEFGHIJKLMNOPQRSTUVWXYZÅÄÖ".Contains(initial))
         {
            return BadRequest(new
            {
               message = "Choose one letter from A–Z, Å, Ä or Ö."
            });
         }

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
               EF.Functions.Collate(book.AuthorSortName, swedishCollation)
                  .StartsWith(initial));
         }
         else
         {
            return BadRequest(new
            {
               message = "Choose title or author for letter browsing."
            });
         }
      }
      else
      {
         return Ok(Array.Empty<object>());
      }

      return await CatalogueResults(books, cancellationToken);
   }

   // Listing and searching use the same ordering and response fields.
   private async Task<IActionResult> CatalogueResults(
      IQueryable<Book> books,
      CancellationToken cancellationToken)
   {
      var results = await books
         .OrderBy(book => book.Title)
         .ThenBy(book => book.Id)
         .Select(book => new
         {
            book.Id,
            book.Title,
            book.Author,
            book.Edition
         })
         .ToListAsync(cancellationToken);

      return Ok(results);
   }

   // POST /api/books
   // SaveBookRequest checks that the librarian supplied exactly one EPUB source.
   [HttpPost]
   [Authorize(Roles = "Librarian")]
   [Consumes("multipart/form-data")]
   [RequestSizeLimit(MaxEpubBytes + 1024 * 1024)]
   public async Task<IActionResult> CreateBook(
      [FromForm] SaveBookRequest request,
      [FromForm, System.ComponentModel.DataAnnotations.Range(1, 9999)] int? publicationYear,
      [FromServices] IHttpClientFactory httpClientFactory,
      CancellationToken cancellationToken)
   {
      byte[]? bytes;

      try
      {
         if (request.File is not null)
         {
            using var stream = request.File.OpenReadStream();
            bytes = await ReadLimitedAsync(stream, cancellationToken);
         }
         else
         {
            // The EpubDownloads client in Program.cs must disable redirects.
            if (!Uri.TryCreate(request.SourceUrl?.Trim(), UriKind.Absolute, out var url) ||
                url.Scheme != Uri.UriSchemeHttps ||
                !url.IsDefaultPort ||
                url.UserInfo.Length != 0 ||
                !url.IdnHost.Equals("standardebooks.org", StringComparison.OrdinalIgnoreCase))
            {
               return BadRequest(new
               {
                  message = "Use a direct HTTPS EPUB link from standardebooks.org, or upload the file."
               });
            }

            // Apply the deadline to both the connection and the file download.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(
               cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(30));

            using var client = httpClientFactory.CreateClient("EpubDownloads");
            var target = url;
            for (var attempt = 0; ; attempt++)
            {
               using var download = new HttpRequestMessage(HttpMethod.Get, target);
               download.Headers.Accept.ParseAdd("application/epub+zip, application/octet-stream;q=0.9");
               download.Headers.UserAgent.ParseAdd("ShelfAndSound/1.0");
               download.Headers.AcceptEncoding.ParseAdd("identity");

               using var response = await client.SendAsync(
                  download,
                  HttpCompletionOption.ResponseHeadersRead,
                  deadline.Token);

               if (!response.IsSuccessStatusCode)
               {
                  return BadRequest(new
                  {
                     message = $"The book provider returned HTTP {(int)response.StatusCode}. Check the direct EPUB link."
                  });
               }

               var mediaType = response.Content.Headers.ContentType?.MediaType;
               if (string.Equals(mediaType, "text/html", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(mediaType, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase))
               {
                  // The publisher's HTML page starts a second request in browsers.
                  // Only accept one token for the exact EPUB originally requested.
                  using var page = await response.Content.ReadAsStreamAsync(deadline.Token);
                  var html = await ReadLimitedAsync(page, deadline.Token, 128 * 1024);
                  var next = html is null ? null : GetDownloadTarget(url, html);
                  if (attempt != 0 || next is null)
                  {
                     return BadRequest(new
                     {
                        message = "The provider returned a page without a usable EPUB download. Upload the EPUB file instead."
                     });
                  }

                  target = next;
                  continue;
               }

               using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
               bytes = await ReadLimitedAsync(stream, deadline.Token);
               break;
            }
         }
      }
      catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
      {
         return BadRequest(new
         {
            message = "The download timed out. Try again or upload the EPUB."
         });
      }
      catch (HttpRequestException)
      {
         return BadRequest(new
         {
            message = "The download failed. Try again or upload the EPUB."
         });
      }
      catch (IOException) when (!cancellationToken.IsCancellationRequested)
      {
         return BadRequest(new
         {
            message = "Could not read the complete EPUB. Please try again."
         });
      }

      if (bytes is null)
      {
         return StatusCode(StatusCodes.Status413PayloadTooLarge, new
         {
            message = $"Choose an EPUB file of {MaxEpubBytes / (1024 * 1024)} MiB or less."
         });
      }

      if (!HasEpubPackage(bytes, out var packageError))
      {
         return BadRequest(new
         {
            message = packageError
         });
      }

      var book = new Book
      {
         Id = Guid.NewGuid(),
         Title = request.Title.Trim(),
         Author = request.Author.Trim(),
         AuthorSortName = request.AuthorSortName?.Trim(),
         Edition = request.Edition?.Trim(),
         Publisher = string.IsNullOrWhiteSpace(request.Publisher) ? null : request.Publisher.Trim(),
         PublicationYear = publicationYear
      };

      // Uploaded files and downloaded EPUBs share the same transaction.
      try
      {
         await registrationService.RegisterBookAsync(
            book, bytes, "epub", cancellationToken);
      }
      catch (Exception ex) when (ex is InvalidDataException or XmlException or EndOfStreamException)
      {
         return BadRequest(new
         {
            message = "Could not read the EPUB chapters or resources. Check the file and try again."
         });
      }

      return StatusCode(StatusCodes.Status201Created, new
      {
         book.Id,
         book.Title,
         book.Author,
         book.AuthorSortName,
         book.Edition,
         book.Publisher,
         book.PublicationYear
      });
   }

   private static Uri? GetDownloadTarget(Uri original, byte[] html)
   {
      if (!original.AbsolutePath.EndsWith(".epub", StringComparison.OrdinalIgnoreCase))
         return null;

      // Match the publisher's refresh tag only. Never fetch arbitrary HTML links.
      const string pattern = """<meta\s+http-equiv=["']refresh["']\s+content=["']0;\s*url=([^"'<>\s?]+)\?download-token=([A-Za-z0-9._~-]+)["']\s*/?>""";
      var match = System.Text.RegularExpressions.Regex.Match(
         System.Text.Encoding.UTF8.GetString(html), pattern,
         System.Text.RegularExpressions.RegexOptions.IgnoreCase |
         System.Text.RegularExpressions.RegexOptions.CultureInvariant |
         System.Text.RegularExpressions.RegexOptions.NonBacktracking);

      if (!match.Success || match.Groups[2].Length > 512 || match.Groups[1].Value != original.AbsolutePath)
         return null;

      // Reuse the validated HTTPS origin and path. Only the query changes.
      return new UriBuilder(original)
      {
         Query = "download-token=" + match.Groups[2].Value,
         Fragment = string.Empty
      }.Uri;
   }

   // Count the bytes as they arrive, including when a server omits Content-Length.
   private static async Task<byte[]?> ReadLimitedAsync(
      Stream stream,
      CancellationToken cancellationToken, int limit = MaxEpubBytes)
   {
      using var output = new MemoryStream();
      var buffer = new byte[81920];

      int count;
      while ((count = await stream.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
      {
         if (output.Length + count > limit)
            return null;

         output.Write(buffer, 0, count);
      }

      return output.ToArray();
   }

   // Inspect the EPUB container and publication package without extracting files.
   private static bool HasEpubPackage(byte[] bytes, out string packageError)
   {
      packageError = "The content is empty or is not a readable ZIP archive. Choose a valid EPUB.";
      if (bytes.Length == 0) return false;

      try
      {
         using var stream = new MemoryStream(bytes);
         using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

         packageError = "The EPUB mimetype entry is missing or invalid.";
         var mime = archive.GetEntry("mimetype");
         if (mime is null || mime.Length != "application/epub+zip"u8.Length)
            return false;

         using var mimeStream = mime.Open();
         Span<byte> signature = stackalloc byte["application/epub+zip"u8.Length];
         mimeStream.ReadExactly(signature);

         if (!signature.SequenceEqual("application/epub+zip"u8))
            return false;

         XNamespace containerNs = "urn:oasis:names:tc:opendocument:xmlns:container";
         XNamespace packageNs = "http://www.idpf.org/2007/opf";

         packageError = "The EPUB container.xml is missing, too large or invalid.";
         var container = ReadXml(archive.GetEntry("META-INF/container.xml"), 65536);
         var rootfiles = container?.Root?.Element(containerNs + "rootfiles");

         if (rootfiles is null)
            return false;

         packageError = "The EPUB publication package is missing, too large or lacks a valid manifest or reading order.";
         foreach (var rootfile in rootfiles.Elements(containerNs + "rootfile"))
         {
            var path = (string?)rootfile.Attribute("full-path");

            if (string.IsNullOrWhiteSpace(path))
               continue;

            var package = ReadXml(archive.GetEntry(path), 2 * 1024 * 1024)?.Root;

            // The manifest lists the resources. The spine gives their reading order.
            if (package?.Name == packageNs + "package" &&
                package.Element(packageNs + "manifest") is not null &&
                package.Element(packageNs + "spine")?.Element(packageNs + "itemref") is not null)
            {
               return true;
            }
         }

         return false;
      }
      catch (InvalidDataException)
      {
         return false;
      }
      catch (IOException)
      {
         return false;
      }
      catch (XmlException)
      {
         packageError = "The EPUB metadata contains invalid or unsupported XML.";
         return false;
      }
   }

   private static XDocument? ReadXml(ZipArchiveEntry? entry, int limit)
   {
      if (entry is null || entry.Length > limit)
         return null;

      using var stream = entry.Open();
      using var reader = XmlReader.Create(stream, new XmlReaderSettings
      {
         DtdProcessing = DtdProcessing.Prohibit,
         XmlResolver = null,
         MaxCharactersInDocument = limit
      });

      return XDocument.Load(reader);
   }

   // DELETE /api/books/{id}
   // Archiving keeps the catalogue record, EPUB and loan history.
   [HttpDelete("{id:guid}")]
   [Authorize(Roles = "Librarian")]
   public async Task<IActionResult> ArchiveBook(
      Guid id,
      CancellationToken cancellationToken)
   {
      await using var transaction = await context.Database.BeginTransactionAsync(
         System.Data.IsolationLevel.Serializable, cancellationToken);

      var book = await context.Books.SingleOrDefaultAsync(
         book => book.Id == id && book.ArchivedAt == null,
         cancellationToken);

      if (book is null)
      {
         return NotFound(new
         {
            message = "No active book was found with this ID."
         });
      }

      var now = DateTimeOffset.UtcNow;
      if (await context.Loans.AnyAsync(
         loan => loan.BookId == id && loan.ReturnedAt == null && loan.DueAt > now,
         cancellationToken))
      {
         return Conflict(new
         {
            message = "This book is on loan. It must be returned or expire before you can archive it."
         });
      }

      book.ArchivedAt = now;
      await context.SaveChangesAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);

      return Ok(new
      {
         message = "Book archived.",
         book.Id,
         book.Title,
         book.ArchivedAt
      });
   }
}