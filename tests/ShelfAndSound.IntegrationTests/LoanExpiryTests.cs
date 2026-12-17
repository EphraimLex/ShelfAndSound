using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;
using ShelfAndSound.Api.Services;

namespace ShelfAndSound.IntegrationTests;

public class LoanExpiryTests
{
   [Fact]
   public async Task RenewedLoan_ExpiresAtDeadline_CreatesOneNotice_AndAllowsReborrowingAfterOneMonth()
   {
      var databaseName = $"ShelfAndSound_Test_{Guid.NewGuid():N}";
      var connectionString =
         $@"Server=localhost\SQLEXPRESS;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";

      var options = new DbContextOptionsBuilder<ShelfAndSoundDbContext>()
         .UseSqlServer(connectionString)
         .Options;

      await using var db = new ShelfAndSoundDbContext(options);
      var token = CancellationToken.None;

      try
      {
         await db.Database.MigrateAsync(token);

         // Keep the same fractional-second precision as a real loan.
         var borrowedAt = new DateTimeOffset(
            2026, 12, 9, 11, 2, 53, TimeSpan.Zero).AddTicks(4_813_916);

         var clock = new TestClock(borrowedAt);
         var service = new LoanService(db, clock);
         var reader = new BookReaderService(service, new SqlBookResourceStorage(db));

         // The service needs a member row for the loan's foreign key.
         var member = new IdentityUser { UserName = "expiry-test-reader" };
         var book = new Book
         {
            Id = Guid.NewGuid(),
            Title = "The Harbour",
            Author = "M. A. Lind"
         };

         db.Users.Add(member);
         db.Books.Add(book);

         // A single XHTML resource is enough to test the reader's access checks.
         const string resourcePath = "EPUB/text/chapter-1.xhtml";
         const string contentType = "application/xhtml+xml";
         var expectedContent = Encoding.UTF8.GetBytes(
            """<html xmlns="http://www.w3.org/1999/xhtml"><head><title>The Last Ferry</title></head><body><p>Mira reached the harbour.</p></body></html>""");

         db.BookResources.Add(new BookResource
         {
            BookId = book.Id,
            ResourcePath = resourcePath,
            ContentType = contentType,
            Content = expectedContent
         });

         await db.SaveChangesAsync(token);

         // Renew one tick before the original 30-day deadline.
         var loan = await service.BorrowAsync(book.Id, member.Id, token);
         var originalDueAt = borrowedAt.AddDays(30);
         Assert.Equal(originalDueAt, loan.DueAt);

         clock.SetUtcNow(originalDueAt.AddTicks(-1));
         var renewed = await service.ExtendAsync(loan.Id, member.Id, token);

         var dueAt = originalDueAt.AddDays(30);
         Assert.Equal(dueAt, renewed.DueAt);
         Assert.False(renewed.CanExtend);

         var secondRenewal = await Assert.ThrowsAsync<LoanConflictException>(
            () => service.ExtendAsync(loan.Id, member.Id, token));

         Assert.Equal("already_extended", secondRenewal.Code);

         // The original deadline passes, but the renewed loan remains active.
         clock.SetUtcNow(originalDueAt);
         Assert.Empty(await service.GetExpiryNoticesAsync(member.Id, token));

         // One tick before the renewed deadline, the member can still read.
         clock.SetUtcNow(dueAt.AddTicks(-1));
         var resource = await reader.GetResourceAsync(
            loan.Id, member.Id, resourcePath, token);

         Assert.NotNull(resource);
         Assert.Equal(book.Id, resource.BookId);
         Assert.Equal(resourcePath, resource.ResourcePath);
         Assert.Equal(contentType, resource.ContentType);
         Assert.Equal(expectedContent, resource.Content);
         Assert.Single(await service.GetActiveLoansAsync(member.Id, token));
         Assert.Empty(await service.GetExpiryNoticesAsync(member.Id, token));

         // At the exact deadline, the loan disappears from My Loans.
         clock.SetUtcNow(dueAt);
         Assert.Empty(await service.GetActiveLoansAsync(member.Id, token));

         var readError = await Assert.ThrowsAsync<LoanConflictException>(
            () => reader.GetResourceAsync(loan.Id, member.Id, resourcePath, token));
         Assert.Equal("loan_not_active", readError.Code);

         var returnError = await Assert.ThrowsAsync<LoanConflictException>(
            () => service.ReturnAsync(loan.Id, member.Id, token));
         Assert.Equal("loan_not_active", returnError.Code);

         var extendError = await Assert.ThrowsAsync<LoanConflictException>(
            () => service.ExtendAsync(loan.Id, member.Id, token));
         Assert.Equal("loan_expired", extendError.Code);

         // Opening My Loans twice creates exactly one saved expiry notice.
         var eligibleAgainAt = dueAt.AddMonths(1);
         var notice = Assert.Single(
            await service.GetExpiryNoticesAsync(member.Id, token));

         Assert.Equal(loan.Id, notice.LoanId);
         Assert.Equal(dueAt, notice.ExpiredAt);
         Assert.Equal(eligibleAgainAt, notice.EligibleAgainAt);

         var sameNotice = Assert.Single(
            await service.GetExpiryNoticesAsync(member.Id, token));

         Assert.Equal(notice, sameNotice);
         Assert.Equal(1, await db.ExpiryNotices.CountAsync(token));

         // One tick before eligibility, this member still cannot reborrow The Harbour.
         clock.SetUtcNow(eligibleAgainAt.AddTicks(-1));

         var borrowError = await Assert.ThrowsAsync<LoanConflictException>(
            () => service.BorrowAsync(book.Id, member.Id, token));

         Assert.Equal("waiting_period", borrowError.Code);

         // Keep the clock at the same instant for both borrowing checks below.
         var secondMember = new IdentityUser { UserName = "reader2" };
         var otherBook = new Book
         {
            Id = Guid.NewGuid(),
            Title = "Winter Letters",
            Author = "A. Vale"
         };

         db.Users.Add(secondMember);
         db.Books.Add(otherBook);
         await db.SaveChangesAsync(token);

         // Another member can borrow The Harbour during the first member's wait.
         var secondMemberLoan = await service.BorrowAsync(
            book.Id, secondMember.Id, token);

         Assert.Equal(secondMember.Id, secondMemberLoan.MemberId);
         Assert.Equal(book.Id, secondMemberLoan.BookId);

         // The first member can borrow Winter Letters during that same wait.
         var otherBookLoan = await service.BorrowAsync(
            otherBook.Id, member.Id, token);

         Assert.Equal(member.Id, otherBookLoan.MemberId);
         Assert.Equal(otherBook.Id, otherBookLoan.BookId);

         // At the exact eligibility time, the first member can reborrow The Harbour.
         clock.SetUtcNow(eligibleAgainAt);
         var newLoan = await service.BorrowAsync(book.Id, member.Id, token);

         Assert.NotEqual(loan.Id, newLoan.Id);
         Assert.Equal(eligibleAgainAt, newLoan.BorrowedAt);

         // Count only this member's history for The Harbour:
         // the expired loan and the new loan created when eligibility reopened.
         Assert.Equal(2, await db.Loans.CountAsync(
            savedLoan => savedLoan.MemberId == member.Id
               && savedLoan.BookId == book.Id,
            token));
      }
      finally
      {
         await db.Database.EnsureDeletedAsync();
      }
   }
}
