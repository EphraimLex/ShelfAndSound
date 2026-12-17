using System.Xml;
using System.Xml.Linq;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

internal static class EpubReadingOrderValidator
{
   private const long MaxXmlBytes = 8 * 1024 * 1024;
   private const long MaxTotalXmlBytes = 64 * 1024 * 1024;

   public static void Validate(IReadOnlyList<BookResource> resources)
   {
      var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
      foreach (var resource in resources)
      {
         if (!files.TryAdd(resource.ResourcePath, resource.Content))
            throw new InvalidDataException("Duplicate EPUB resource path.");
      }

      long remainingBytes = MaxTotalXmlBytes;

      XDocument ReadXml(string path)
      {
         if (!files.TryGetValue(path, out var entry))
            throw new InvalidDataException($"Missing EPUB entry: {path}");

         if (entry.Length > MaxXmlBytes || entry.Length > remainingBytes)
            throw new InvalidDataException("The EPUB content is too large to import.");

         remainingBytes -= entry.Length;

         var settings = new XmlReaderSettings
         {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = MaxXmlBytes
         };

         using var input = new MemoryStream(entry, writable: false);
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

      var hasReadableText = false;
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

         // Resolve the extracted resource in memory. No network request is made.
         var path = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
         var document = ReadXml(path);
         var body = document.Root?.Element(xhtml + "body");
         if (body is null)
            continue;

         body.Descendants()
            .Where(e => e.Name == xhtml + "script" || e.Name == xhtml + "style")
            .Remove();

         // Check every linear document, even after finding readable text.
         if (!hasReadableText && body.DescendantNodes().OfType<XText>()
            .Any(node => !string.IsNullOrWhiteSpace(node.Value)))
         {
            hasReadableText = true;
         }
      }

      if (!hasReadableText)
         throw new InvalidDataException("The EPUB contains no readable text documents.");
   }
}
