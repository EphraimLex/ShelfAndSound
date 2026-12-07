using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Data;

// Represents a session with the database for catalogue books and member accounts.
public class ShelfAndSoundDbContext : IdentityDbContext<IdentityUser>
{
   // Dependency injection supplies the options configured in Program.cs.
   public ShelfAndSoundDbContext(DbContextOptions<ShelfAndSoundDbContext> options)
       : base(options)
   {
   }

   // Use this property to query and save books.
   public DbSet<Book> Books => Set<Book>();
}