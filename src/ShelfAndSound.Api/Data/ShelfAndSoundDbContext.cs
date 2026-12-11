using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Data;

// Represents a database session for the catalogue, accounts, loans, and expiry notices.
public class ShelfAndSoundDbContext : IdentityDbContext<IdentityUser>
{
   public ShelfAndSoundDbContext(DbContextOptions<ShelfAndSoundDbContext> options)
       : base(options)
   {
   }

   public DbSet<Book> Books => Set<Book>();
   public DbSet<Loan> Loans => Set<Loan>();
   public DbSet<Chapter> Chapters => Set<Chapter>();
   public DbSet<ExpiryNotice> ExpiryNotices => Set<ExpiryNotice>();

   protected override void OnModelCreating(ModelBuilder modelBuilder)
   {
      // Apply the built-in Identity configuration for users and roles.
      base.OnModelCreating(modelBuilder);

      var chapter = modelBuilder.Entity<Chapter>();

      // Each chapter belongs to one book, and a book can have many chapters.
      chapter.HasOne<Book>()
         .WithMany()
         .HasForeignKey(c => c.BookId);

      // Chapter numbers must be unique within each book.
      chapter.HasIndex(c => new { c.BookId, c.ChapterNumber })
         .IsUnique();

      // LoanId is also the primary key declared in ExpiryNotice.cs.
      // A loan can have zero or one notice, and each notice belongs to one loan.
      modelBuilder.Entity<ExpiryNotice>()
         .HasOne(notice => notice.Loan)
         .WithOne()
         .HasForeignKey<ExpiryNotice>(notice => notice.LoanId);
   }
}