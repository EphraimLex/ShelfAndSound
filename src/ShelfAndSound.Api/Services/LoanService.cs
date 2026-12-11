using System.Data;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

public class LoanService : ILoanService
{
   private readonly ShelfAndSoundDbContext dbContext;
   private readonly TimeProvider clock;

   // Dependency injection supplies the database context and the clock.
   public LoanService(ShelfAndSoundDbContext dbContext, TimeProvider clock)
   {
      this.dbContext = dbContext;
      this.clock = clock;
   }

   public async Task<Loan> BorrowAsync(
      Guid bookId,
      string memberId,
      CancellationToken cancellationToken)
   {
      await using var transaction = await dbContext.Database
         .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

      // Lock this member's row until the transaction ends. If the member
      // clicks Borrow twice, the second request sees the first saved loan.
      await dbContext.Users
         .FromSqlInterpolated(
            $"SELECT * FROM [AspNetUsers] WITH (UPDLOCK) WHERE [Id] = {memberId}")
         .AsNoTracking()
         .Select(user => user.Id)
         .SingleAsync(cancellationToken);

      // Archived books remain in loan history but cannot be borrowed.
      var book = await dbContext.Books.SingleOrDefaultAsync(
         book => book.Id == bookId && book.ArchivedAt == null,
         cancellationToken);

      if (book is null)
      {
         throw new KeyNotFoundException("This book is unavailable for borrowing.");
      }

      // Check this member's history for this title. Other members can
      // borrow the same book, and a timely return allows immediate reborrowing.
      var latestUnreturnedDueAt = await dbContext.Loans
         .Where(loan => loan.MemberId == memberId
            && loan.BookId == bookId
            && loan.ReturnedAt == null)
         .OrderByDescending(loan => loan.DueAt)
         .Select(loan => (DateTimeOffset?)loan.DueAt)
         .FirstOrDefaultAsync(cancellationToken);

      var now = clock.GetUtcNow();

      if (latestUnreturnedDueAt is DateTimeOffset dueAt)
      {
         if (now < dueAt)
         {
            throw new LoanConflictException(
               "already_borrowed",
               "You already have an active loan for this title.");
         }

         // After expiry, the member must wait one calendar month from
         // the due date before borrowing this title again.
         var eligibleAgainAt = dueAt.AddMonths(1);

         if (now < eligibleAgainAt)
         {
            throw new LoanConflictException(
               "waiting_period",
               "The waiting period for this title is still active.",
               eligibleAgainAt);
         }
      }

      // Every successful borrowing creates a separate loan history entry.
      var loan = new Loan
      {
         Id = Guid.NewGuid(),
         BookId = bookId,
         Book = book,
         MemberId = memberId,
         BorrowedAt = now,
         DueAt = now.AddDays(30)
      };

      dbContext.Loans.Add(loan);
      await dbContext.SaveChangesAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);

      return loan;
   }

   // Get the signed-in member's active loans for the My Loans view.
   public async Task<List<ActiveLoanResponse>> GetActiveLoansAsync(
      string memberId,
      CancellationToken cancellationToken)
   {
      return await ActiveLoansForMember(memberId)
         .OrderBy(loan => loan.DueAt)
         .ThenBy(loan => loan.Id)
         .Select(loan => new ActiveLoanResponse(
            loan.Id,
            loan.BookId,
            loan.Book.Title,
            loan.Book.Author,
            loan.DueAt,
            // An active loan can be extended once. ExtendedAt is null until that extension is used.
            loan.ExtendedAt == null))
         .ToListAsync(cancellationToken);
   }

   public async Task<List<ExpiryNoticeResponse>> GetExpiryNoticesAsync(
   string memberId,
   CancellationToken cancellationToken)
   {
      await using var transaction = await dbContext.Database
         .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

      // Use the same member-row lock as BorrowAsync. If two browser tabs
      // request notices together, the second sees what the first saved.
      await dbContext.Users
         .FromSqlInterpolated(
            $"SELECT * FROM [AspNetUsers] WITH (UPDLOCK) WHERE [Id] = {memberId}")
         .AsNoTracking()
         .Select(user => user.Id)
         .SingleAsync(cancellationToken);

      var now = clock.GetUtcNow();

      var expiredLoansWithoutNotice = await dbContext.Loans
         .Where(loan => loan.MemberId == memberId
            && loan.ReturnedAt == null
            && loan.DueAt <= now
            && !dbContext.ExpiryNotices.Any(notice => notice.LoanId == loan.Id))
         .Select(loan => new { loan.Id, loan.DueAt })
         .ToListAsync(cancellationToken);

      foreach (var loan in expiredLoansWithoutNotice)
      {
         dbContext.ExpiryNotices.Add(new ExpiryNotice
         {
            LoanId = loan.Id,
            ExpiredAt = loan.DueAt,
            EligibleAgainAt = loan.DueAt.AddMonths(1)
         });
      }

      if (expiredLoansWithoutNotice.Count > 0)
      {
         await dbContext.SaveChangesAsync(cancellationToken);
      }

      var notices = await dbContext.ExpiryNotices
         .Where(notice => notice.Loan.MemberId == memberId)
         .OrderByDescending(notice => notice.ExpiredAt)
         .ThenBy(notice => notice.LoanId)
         .Select(notice => new ExpiryNoticeResponse(
            notice.LoanId,
            notice.Loan.Book.Title,
            notice.ExpiredAt,
            notice.EligibleAgainAt))
         .ToListAsync(cancellationToken);

      await transaction.CommitAsync(cancellationToken);
      return notices;
   }

   // Return one active loan belonging to the signed-in member.
   public async Task ReturnAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      var now = clock.GetUtcNow();

      // Check ownership and eligibility in the same SQL update.
      // If two return requests arrive together, only one can set ReturnedAt.
      var updatedRows = await dbContext.Loans
         .Where(loan => loan.Id == loanId
            && loan.MemberId == memberId
            && loan.ReturnedAt == null
            && loan.DueAt > now)
         .ExecuteUpdateAsync(
            setters => setters.SetProperty(loan => loan.ReturnedAt, now),
            cancellationToken);

      if (updatedRows == 1)
      {
         return;
      }

      var ownsLoan = await MemberOwnsLoanAsync(loanId, memberId, cancellationToken);

      if (!ownsLoan)
      {
         throw new KeyNotFoundException("The loan could not be found.");
      }

      throw new LoanConflictException(
         "loan_not_active",
         "This loan has already been returned or has expired.");
   }

   // List chapter numbers and titles in reading order for this loan's book.
   public async Task<List<ChapterSummaryResponse>> GetChaptersAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      var result = await ActiveLoansForMember(memberId)
         .Where(loan => loan.Id == loanId)
         .Select(loan => new
         {
            Chapters = dbContext.Chapters
               .Where(chapter => chapter.BookId == loan.BookId)
               .OrderBy(chapter => chapter.ChapterNumber)
               .Select(chapter => new ChapterSummaryResponse(
                  chapter.ChapterNumber,
                  chapter.Title))
               .ToList()
         })
         .SingleOrDefaultAsync(cancellationToken);

      if (result is null)
      {
         throw await GetReadingAccessExceptionAsync(loanId, memberId, cancellationToken);
      }

      // An active loan can have an empty list if no chapters have been added.
      return result.Chapters;
   }

   // Retrieve the selected chapter's text through the member's active loan.
   public async Task<ChapterDetailResponse?> GetChapterAsync(
      Guid loanId,
      int chapterNumber,
      string memberId,
      CancellationToken cancellationToken)
   {
      var result = await ActiveLoansForMember(memberId)
         .Where(loan => loan.Id == loanId)
         .Select(loan => new
         {
            Chapter = dbContext.Chapters
               .Where(chapter => chapter.BookId == loan.BookId
                  && chapter.ChapterNumber == chapterNumber)
               .Select(chapter => new ChapterDetailResponse(
                  chapter.ChapterNumber,
                  chapter.Title,
                  chapter.Text))
               .FirstOrDefault()
         })
         .SingleOrDefaultAsync(cancellationToken);

      if (result is null)
      {
         throw await GetReadingAccessExceptionAsync(loanId, memberId, cancellationToken);
      }

      // A null Chapter means the loan is active but this chapter number is missing.
      return result.Chapter;
   }

   // Shared by My Loans and the reader. Access ends at the exact due time.
   private IQueryable<Loan> ActiveLoansForMember(string memberId)
   {
      var now = clock.GetUtcNow();

      return dbContext.Loans.Where(loan =>
         loan.MemberId == memberId &&
         loan.ReturnedAt == null &&
         loan.DueAt > now);
   }

   private Task<bool> MemberOwnsLoanAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      return dbContext.Loans.AnyAsync(
         loan => loan.Id == loanId && loan.MemberId == memberId,
         cancellationToken);
   }

   // Called only when the chapter query found no active loan for this member.
   private async Task<Exception> GetReadingAccessExceptionAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      var ownsLoan = await MemberOwnsLoanAsync(loanId, memberId, cancellationToken);

      if (!ownsLoan)
      {
         // An unknown ID and another member's loan receive the same response.
         return new KeyNotFoundException("The loan could not be found.");
      }

      return new LoanConflictException(
         "loan_not_active",
         "Reading access ended because this loan was returned or expired.");
   }

   public async Task<ActiveLoanResponse> ExtendAsync(
   Guid loanId,
   string memberId,
   CancellationToken cancellationToken)
   {
      var now = clock.GetUtcNow();

      // Check eligibility and save the renewal in one database update.
      // If two requests arrive together, only one can set ExtendedAt.
      var updatedRows = await dbContext.Loans
         .Where(loan => loan.Id == loanId
            && loan.MemberId == memberId
            && loan.ReturnedAt == null
            && loan.DueAt > now
            && loan.ExtendedAt == null)
         .ExecuteUpdateAsync(
            setters => setters
               .SetProperty(loan => loan.ExtendedAt, now)
               .SetProperty(loan => loan.DueAt, loan => loan.DueAt.AddDays(30)),
            cancellationToken);

      if (updatedRows == 1)
      {
         return await dbContext.Loans
            .Where(loan => loan.Id == loanId && loan.MemberId == memberId)
            .Select(loan => new ActiveLoanResponse(
               loan.Id,
               loan.BookId,
               loan.Book.Title,
               loan.Book.Author,
               loan.DueAt,
               false))
            .SingleAsync(cancellationToken);
      }

      // Only inspect a loan owned by this member.
      var existingLoan = await dbContext.Loans
         .Where(loan => loan.Id == loanId && loan.MemberId == memberId)
         .Select(loan => new { loan.ReturnedAt, loan.DueAt })
         .SingleOrDefaultAsync(cancellationToken);

      if (existingLoan is null)
      {
         throw new KeyNotFoundException("We couldn’t find this loan in your account.");
      }

      if (existingLoan.ReturnedAt is not null)
      {
         throw new LoanConflictException(
            "loan_returned",
            "You already returned this book, so this loan cannot be extended.");
      }

      if (existingLoan.DueAt <= now)
      {
         throw new LoanConflictException(
            "loan_expired",
            "This loan has expired and can no longer be extended.");
      }

      throw new LoanConflictException(
         "already_extended",
         "You have already extended this loan once.");
   }

}