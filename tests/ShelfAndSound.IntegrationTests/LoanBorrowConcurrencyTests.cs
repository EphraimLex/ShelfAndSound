using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;
using ShelfAndSound.Api.Services;

namespace ShelfAndSound.IntegrationTests;

public class LoanBorrowConcurrencyTests
{
   [Fact]
   public async Task TwoConcurrentBorrows_SameMemberAndBook_CreateOnlyOneLoan()
   {
      var databaseName = $"ShelfAndSound_Test_{Guid.NewGuid():N}";
      var connectionString =
         $@"Server=localhost\SQLEXPRESS;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";

      var options = new DbContextOptionsBuilder<ShelfAndSoundDbContext>()
         .UseSqlServer(connectionString)
         .Options;

      var token = CancellationToken.None;
      var borrowedAt = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
      var clock = new TestClock(borrowedAt);

      await using var setupDb = new ShelfAndSoundDbContext(options);

      try
      {
         await setupDb.Database.MigrateAsync(token);

         var member = new IdentityUser { UserName = "borrow-test-reader" };
         var book = new Book
         {
            Id = Guid.NewGuid(),
            Title = "The Harbour",
            Author = "M. A. Lind"
         };

         setupDb.Users.Add(member);
         setupDb.Books.Add(book);
         await setupDb.SaveChangesAsync(token);

         // Each browser request uses a separate context and SQL connection.
         await using var firstDb = new ShelfAndSoundDbContext(options);
         await using var secondDb = new ShelfAndSoundDbContext(options);
         using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
         var ct = timeout.Token;
         await firstDb.Database.OpenConnectionAsync(ct);
         await secondDb.Database.OpenConnectionAsync(ct);

         var start = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

         async Task<Loan?> AttemptBorrowAsync(ShelfAndSoundDbContext db)
         {
            var service = new LoanService(db, clock);
            await start.Task.WaitAsync(ct);
            try
            {
               return await service.BorrowAsync(book.Id, member.Id, ct);
            }
            catch (LoanConflictException ex) when (ex.Code == "already_borrowed")
            {
               return null;
            }
         }

         var first = AttemptBorrowAsync(firstDb);
         var second = AttemptBorrowAsync(secondDb);
         start.SetResult(true);
         var outcomes = await Task.WhenAll(first, second);

         // Only the expected duplicate-loan conflict can produce a null result.
         Assert.Single(outcomes, result => result is null);
         var winner = Assert.Single(outcomes.OfType<Loan>());

         // Check all rows for this member and book, including any duplicate.
         await using var verifyDb = new ShelfAndSoundDbContext(options);
         var saved = await verifyDb.Loans.AsNoTracking().SingleAsync(
            loan => loan.MemberId == member.Id && loan.BookId == book.Id, ct);

         Assert.Equal(winner.Id, saved.Id);
         Assert.Null(saved.ReturnedAt);
         Assert.Equal(borrowedAt, saved.BorrowedAt);
         Assert.Equal(borrowedAt.AddDays(30), saved.DueAt);
      }
      finally
      {
         await setupDb.Database.EnsureDeletedAsync();
      }
   }
}
