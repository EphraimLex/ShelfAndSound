using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Data;

// Represents a database session for the catalogue, accounts,
// loans, book resources, expiry notices and reading bookmarks.
public class ShelfAndSoundDbContext : IdentityDbContext<IdentityUser>
{
   public ShelfAndSoundDbContext(
      DbContextOptions<ShelfAndSoundDbContext> options)
      : base(options)
   {
   }

   public DbSet<Book> Books => Set<Book>();
   public DbSet<BookEpub> BookEpubs => Set<BookEpub>();
   public DbSet<BookResource> BookResources => Set<BookResource>();
   public DbSet<Loan> Loans => Set<Loan>();
   public DbSet<Chapter> Chapters => Set<Chapter>();
   public DbSet<ExpiryNotice> ExpiryNotices => Set<ExpiryNotice>();
   public DbSet<ReadingBookmark> ReadingBookmarks => Set<ReadingBookmark>();

   protected override void OnModelCreating(ModelBuilder modelBuilder)
   {
      // Apply the built-in Identity configuration for users and roles.
      base.OnModelCreating(modelBuilder);

      // ---------------------------------------------------------
      // Books
      // ---------------------------------------------------------

      var book = modelBuilder.Entity<Book>();

      // The seed uses this key to find a sample book
      // even after its title changes.
      book.Property(b => b.SeedKey)
         .HasMaxLength(64);

      // Only books with a seed key participate in this unique index.
      book.HasIndex(b => b.SeedKey)
         .IsUnique()
         .HasFilter("[SeedKey] IS NOT NULL");

      // ---------------------------------------------------------
      // Original EPUB files
      // ---------------------------------------------------------

      var epub = modelBuilder.Entity<BookEpub>();

      // Each catalogue edition can have one original EPUB.
      epub.HasKey(e => e.BookId);

      epub.HasOne<Book>()
         .WithOne()
         .HasForeignKey<BookEpub>(e => e.BookId);

      // ---------------------------------------------------------
      // Book resources
      // ---------------------------------------------------------

      var resource = modelBuilder.Entity<BookResource>();

      // Each resource path must be unique within its book.
      resource.HasKey(r => new
      {
         r.BookId,
         r.ResourcePath
      });

      // Preserve case-sensitive resource paths.
      // Limit the length to fit the SQL Server composite key.
      resource.Property(r => r.ResourcePath)
         .HasMaxLength(440)
         .UseCollation("Latin1_General_100_BIN2")
         .IsRequired();

      // Identifies the media type of the resource.
      // Examples: application/xhtml+xml, text/css, image/jpeg.
      resource.Property(r => r.ContentType)
         .HasMaxLength(255)
         .IsRequired();

      // Preserve the original binary content of each resource.
      resource.Property(r => r.Content)
         .HasColumnType("varbinary(max)")
         .IsRequired();

      // One book can contain many resources.
      // Permanently deleting a book removes its resources.
      resource.HasOne<Book>()
         .WithMany()
         .HasForeignKey(r => r.BookId)
         .OnDelete(DeleteBehavior.Cascade);

      // ---------------------------------------------------------
      // Chapters
      // ---------------------------------------------------------

      var chapter = modelBuilder.Entity<Chapter>();

      chapter.HasOne<Book>()
         .WithMany()
         .HasForeignKey(c => c.BookId);

      // Chapter numbers must be unique within each book.
      chapter.HasIndex(c => new
      {
         c.BookId,
         c.ChapterNumber
      })
      .IsUnique();

      // ---------------------------------------------------------
      // Expiry notices
      // ---------------------------------------------------------

      // A loan can have one expiry notice.
      modelBuilder.Entity<ExpiryNotice>()
         .HasOne(notice => notice.Loan)
         .WithOne()
         .HasForeignKey<ExpiryNotice>(notice => notice.LoanId);

      // ---------------------------------------------------------
      // Reading bookmarks
      // ---------------------------------------------------------

      var bookmark = modelBuilder.Entity<ReadingBookmark>();

      // Saving a new place updates the member's bookmark
      // for this edition.
      bookmark.HasKey(b => new
      {
         b.MemberId,
         b.BookId
      });

      bookmark.Property(b => b.Location)
         .IsRequired();

      bookmark.HasOne<IdentityUser>()
         .WithMany()
         .HasForeignKey(b => b.MemberId);

      // Linking to the edition lets the bookmark survive
      // a return and a later loan.
      bookmark.HasOne<Book>()
         .WithMany()
         .HasForeignKey(b => b.BookId);
   }
}