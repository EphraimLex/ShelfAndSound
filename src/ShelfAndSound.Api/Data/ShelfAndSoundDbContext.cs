using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Data;

// Represents a database session for the catalogue, accounts, loans,
// expiry notices, and reading bookmarks.
public class ShelfAndSoundDbContext : IdentityDbContext<IdentityUser>
{
   public ShelfAndSoundDbContext(DbContextOptions<ShelfAndSoundDbContext> options)
      : base(options)
   {
   }

   public DbSet<Book> Books => Set<Book>();
   public DbSet<BookEpub> BookEpubs => Set<BookEpub>();
   public DbSet<Loan> Loans => Set<Loan>();
   public DbSet<Chapter> Chapters => Set<Chapter>();
   public DbSet<ExpiryNotice> ExpiryNotices => Set<ExpiryNotice>();
   public DbSet<ReadingBookmark> ReadingBookmarks => Set<ReadingBookmark>();

   protected override void OnModelCreating(ModelBuilder modelBuilder)
   {
      // Apply the built-in Identity configuration for users and roles.
      base.OnModelCreating(modelBuilder);

      var book = modelBuilder.Entity<Book>();

      // The seed uses this key to find a sample book even after its title changes.
      book.Property(b => b.SeedKey)
         .HasMaxLength(64);

      // Only books with a seed key participate in this unique index.
      book.HasIndex(b => b.SeedKey)
         .IsUnique()
         .HasFilter("[SeedKey] IS NOT NULL");

      var epub = modelBuilder.Entity<BookEpub>();

      // Each catalogue edition can have one original EPUB.
      epub.HasKey(e => e.BookId);

      epub.HasOne<Book>()
         .WithOne()
         .HasForeignKey<BookEpub>(e => e.BookId);

      var chapter = modelBuilder.Entity<Chapter>();

      chapter.HasOne<Book>()
         .WithMany()
         .HasForeignKey(c => c.BookId);

      // Chapter numbers must be unique within each book.
      chapter.HasIndex(c => new { c.BookId, c.ChapterNumber })
         .IsUnique();

      // A loan can have one expiry notice.
      modelBuilder.Entity<ExpiryNotice>()
         .HasOne(notice => notice.Loan)
         .WithOne()
         .HasForeignKey<ExpiryNotice>(notice => notice.LoanId);

      var bookmark = modelBuilder.Entity<ReadingBookmark>();

      // Saving a new place updates the member's bookmark for this edition.
      bookmark.HasKey(b => new { b.MemberId, b.BookId });

      bookmark.Property(b => b.Location)
         .IsRequired();

      bookmark.HasOne<IdentityUser>()
         .WithMany()
         .HasForeignKey(b => b.MemberId);

      // Linking to the edition lets the bookmark survive a return and a later loan.
      bookmark.HasOne<Book>()
         .WithMany()
         .HasForeignKey(b => b.BookId);
   }
}