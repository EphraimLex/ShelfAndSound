using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;
using ShelfAndSound.Api.Services;

namespace ShelfAndSound.IntegrationTests;

public class LoanRenewalConcurrencyTests
{
   [Fact]
   public async Task TwoConcurrentRenewals_ExtendTheSameLoanOnlyOnce()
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

         var member = new IdentityUser { UserName = "renewal-test-reader" };
         var book = new Book
         {
            Id = Guid.NewGuid(),
            Title = "The Harbour",
            Author = "M. A. Lind"
         };

         setupDb.Users.Add(member);
         setupDb.Books.Add(book);
         await setupDb.SaveChangesAsync(token);

         var setupService = new LoanService(setupDb, clock);
         var loan = await setupService.BorrowAsync(book.Id, member.Id, token);

         var originalDueAt = loan.DueAt;
         var expectedDueAt = originalDueAt.AddDays(30);
         var renewalTime = borrowedAt.AddDays(5);
         clock.SetUtcNow(renewalTime);

         // Both requests pause here until the test releases them together.
         var start = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

         async Task<string> AttemptRenewalAsync()
         {
            // Each request gets its own context and service.
            await using var requestDb = new ShelfAndSoundDbContext(options);
            var service = new LoanService(requestDb, clock);

            await start.Task;

            try
            {
               var renewed = await service.ExtendAsync(loan.Id, member.Id, token);

               Assert.Equal(expectedDueAt, renewed.DueAt);
               Assert.False(renewed.CanExtend);

               return "extended";
            }
            catch (LoanConflictException ex)
            {
               return ex.Code;
            }
         }

         var firstRequest = AttemptRenewalAsync();
         var secondRequest = AttemptRenewalAsync();

         start.SetResult(true);

         var outcomes = await Task.WhenAll(firstRequest, secondRequest);

         // Either request can win. Exactly one must receive each outcome.
         Assert.Single(outcomes, outcome => outcome == "extended");
         Assert.Single(outcomes, outcome => outcome == "already_extended");

         // Read through a fresh context to verify what SQL Server actually saved.
         await using var verifyDb = new ShelfAndSoundDbContext(options);
         var savedLoan = await verifyDb.Loans
            .AsNoTracking()
            .SingleAsync(saved => saved.Id == loan.Id, token);

         Assert.Equal(expectedDueAt, savedLoan.DueAt);
         Assert.Equal<DateTimeOffset?>(renewalTime, savedLoan.ExtendedAt);
      }
      finally
      {
         await setupDb.Database.EnsureDeletedAsync();
      }
   }
}