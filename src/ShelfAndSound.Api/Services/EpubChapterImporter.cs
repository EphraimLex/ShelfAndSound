using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

public static class EpubChapterImporter
{
   private const long MaxXmlBytes = 8 * 1024 * 1024;
   private const long MaxTotalXmlBytes = 64 * 1024 * 1024;

   public static List<Chapter> ReadChapters(Guid bookId, byte[] epubData)
   {
      using var stream = new MemoryStream(epubData, writable: false);
      using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

      long remainingBytes = MaxTotalXmlBytes;

      XDocument ReadXml(string path)
      {
         var entry = archive.GetEntry(path)
            ?? throw new InvalidDataException($"Missing EPUB entry: {path}");

         if (entry.Length > MaxXmlBytes || entry.Length > remainingBytes)
            throw new InvalidDataException("The EPUB content is too large to import.");

         remainingBytes -= entry.Length;

         var settings = new XmlReaderSettings
         {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = MaxXmlBytes
         };

         using var input = entry.Open();
         using var reader = XmlReader.Create(input, settings);
         return XDocument.Load(reader);
      }

      XNamespace containerNs = "urn:oasis:names:tc:opendocument:xmlns:container";
      XNamespace opf = "http://www.idpf.org/2007/opf";
      XNamespace xhtml = "http://www.w3.org/1999/xhtml";

      var container = ReadXml("META-INF/container.xml");
      var packagePath = (string?)container.Descendants(containerNs + "rootfile")
         .FirstOrDefault()?.Attribute("full-path");

      if (string.IsNullOrWhiteSpace(packagePath))
         throw new InvalidDataException("The EPUB package path is missing.");

      var package = ReadXml(packagePath);
      var manifest = package.Root?.Element(opf + "manifest");
      var spine = package.Root?.Element(opf + "spine");

      if (manifest is null || spine is null)
         throw new InvalidDataException("The EPUB manifest or reading order is missing.");

      var items = new Dictionary<string, XElement>(StringComparer.Ordinal);
      foreach (var item in manifest.Elements(opf + "item"))
      {
         var id = (string?)item.Attribute("id");
         if (string.IsNullOrWhiteSpace(id) || !items.TryAdd(id, item))
            throw new InvalidDataException("The EPUB has an invalid manifest item ID.");
      }

      var chapters = new List<Chapter>();
      var packageUri = new Uri(new Uri("https://epub.invalid/"), packagePath);

      foreach (var reference in spine.Elements(opf + "itemref"))
      {
         if ((string?)reference.Attribute("linear") == "no")
            continue;

         var id = (string?)reference.Attribute("idref");
         if (id is null || !items.TryGetValue(id, out var item))
            throw new InvalidDataException("The reading order refers to a missing item.");

         if ((string?)item.Attribute("media-type") != "application/xhtml+xml")
            continue;

         var href = (string?)item.Attribute("href");
         if (string.IsNullOrWhiteSpace(href) ||
             !Uri.TryCreate(packageUri, href, out var uri) ||
             uri.Scheme != "https" || uri.Host != "epub.invalid")
         {
            throw new InvalidDataException("Invalid EPUB document path.");
         }

         // Look up the document inside the ZIP. No network request is made.
         var path = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
         var document = ReadXml(path);
         var body = document.Root?.Element(xhtml + "body");
         if (body is null)
            continue;

         body.Descendants()
            .Where(e => e.Name == xhtml + "script" || e.Name == xhtml + "style")
            .Remove();

         var heading = body.Descendants().FirstOrDefault(e =>
            e.Name == xhtml + "h1" || e.Name == xhtml + "h2");

         var title = Clean(heading?.Value);
         if (title.Length == 0)
            title = Clean(document.Root?.Element(xhtml + "head")?
               .Element(xhtml + "title")?.Value);

         // Preserve paragraph boundaries and include text outside <p> elements.
         foreach (var br in body.Descendants(xhtml + "br").ToList())
            br.ReplaceWith(new XText("\n"));

         foreach (var block in body.Descendants().Where(e =>
            e.Name.LocalName is "p" or "div" or "section" or "li" or
               "blockquote" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6"
         ).ToList())
         {
            block.AddFirst(new XText("\n\n"));
            block.Add(new XText("\n\n"));
         }

         var paragraphs = body.Value.Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(Clean)
            .Where(p => p.Length > 0);

         var text = string.Join("\n\n", paragraphs);
         if (text.Length == 0)
            continue;

         var number = chapters.Count + 1;
         chapters.Add(new Chapter
         {
            Id = Guid.NewGuid(),
            BookId = bookId,
            ChapterNumber = number,
            Title = title.Length > 0 ? title : $"Chapter {number}",
            Text = text
         });
      }

      if (chapters.Count == 0)
         throw new InvalidDataException("The EPUB contains no readable text documents.");

      return chapters;
   }

   private static string Clean(string? value) =>
      string.Join(" ", (value ?? "").Split(
         (char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}