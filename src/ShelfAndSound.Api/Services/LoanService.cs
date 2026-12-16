using System.Data;
using Microsoft.EntityFrameworkCore;
using ShelfAndSound.Api.Data;
using ShelfAndSound.Api.Models;

namespace ShelfAndSound.Api.Services;

public class LoanService : ILoanService
{
   private readonly ShelfAndSoundDbContext dbContext;
   private readonly TimeProvider clock;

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

      // A second borrow request from this member waits for the first to finish.
      await LockMemberAsync(memberId, cancellationToken);

      var book = await dbContext.Books.SingleOrDefaultAsync(
         book => book.Id == bookId && book.ArchivedAt == null,
         cancellationToken);

      if (book is null)
      {
         throw new KeyNotFoundException("This book is unavailable for borrowing.");
      }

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

         var eligibleAgainAt = dueAt.AddMonths(1);

         if (now < eligibleAgainAt)
         {
            throw new LoanConflictException(
               "waiting_period",
               "The waiting period for this title is still active.",
               eligibleAgainAt);
         }
      }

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
            loan.ExtendedAt == null))
         .ToListAsync(cancellationToken);
   }

   public async Task<List<ExpiryNoticeResponse>> GetExpiryNoticesAsync(
      string memberId,
      CancellationToken cancellationToken)
   {
      await using var transaction = await dbContext.Database
         .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

      await LockMemberAsync(memberId, cancellationToken);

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

   public async Task ReturnAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      var now = clock.GetUtcNow();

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

      return result.Chapters;
   }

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

      return result.Chapter;
   }

   // Verifies that the loan belongs to the member
   // and is still active.
   //
   // Retrieves only the book identifier without loading
   // the original EPUB or any book resources.
   public async Task<Guid> GetActiveLoanBookIdAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      var bookId = await ActiveLoansForMember(memberId)
         .Where(loan => loan.Id == loanId)
         .Select(loan => (Guid?)loan.BookId)
         .SingleOrDefaultAsync(cancellationToken);

      if (bookId is null)
      {
         throw await GetReadingAccessExceptionAsync(
            loanId,
            memberId,
            cancellationToken);
      }

      return bookId.Value;
   }


   // The EPUB viewer opens the original file through the active loan.
   public async Task<(byte[] Content, string ContentType)?> GetBookFileAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      // The loan ID and BookEpubs.BookId are unique. A left join keeps
      // "active loan with no EPUB" distinct from "no active loan".
      var query =
         from loan in ActiveLoansForMember(memberId)
         where loan.Id == loanId
         join epub in dbContext.BookEpubs on loan.BookId equals epub.BookId into files
         from file in files.DefaultIfEmpty()
         select file.EpubData;

      var timer = System.Diagnostics.Stopwatch.StartNew();
      var stage = "preparing command";
      long connectedMs = 0, rowMs = 0;
      var byteCount = 0;
      try
      {
         // Let EF build the parameterized SQL with the original access filters.
         await using var command = query.CreateDbCommand();
         stage = "opening connection";
         await dbContext.Database.OpenConnectionAsync(cancellationToken);
         try
         {
            connectedMs = timer.ElapsedMilliseconds;
            stage = "waiting for row";
            await using var reader = await command.ExecuteReaderAsync(
               CommandBehavior.SequentialAccess | CommandBehavior.SingleRow, cancellationToken);
            var found = await reader.ReadAsync(cancellationToken);
            rowMs = timer.ElapsedMilliseconds;
            if (found)
            {
               stage = "reading EPUB";
               if (await reader.IsDBNullAsync(0, cancellationToken))
               {
                  stage = "missing EPUB";
                  return null;
               }

               await using var source = reader.GetStream(0);
               using var buffer = new MemoryStream();
               await source.CopyToAsync(buffer, 81920, cancellationToken);
               byteCount = checked((int)buffer.Length);
               var content = buffer.ToArray();
               stage = "complete";
               return (content, "application/epub+zip");
            }
         }
         finally
         {
            await dbContext.Database.CloseConnectionAsync();
         }

         // Release the reader before issuing the ownership lookup.
         stage = "no active loan";
         throw await GetReadingAccessExceptionAsync(loanId, memberId, cancellationToken);
      }
      finally
      {
         // Cumulative times from the start of this method. No member data.
         Console.WriteLine($"[EPUB] stage={stage}, connectedAt={connectedMs} ms, " +
            $"rowAt={rowMs} ms, total={timer.ElapsedMilliseconds} ms, bytes={byteCount}");
      }
   }

   public async Task<string?> GetBookmarkAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      var result = await ActiveLoansForMember(memberId)
         .Where(loan => loan.Id == loanId)
         .Select(loan => new
         {
            Location = dbContext.ReadingBookmarks
               .Where(bookmark => bookmark.MemberId == memberId
                  && bookmark.BookId == loan.BookId)
               .Select(bookmark => bookmark.Location)
               .FirstOrDefault()
         })
         .SingleOrDefaultAsync(cancellationToken);

      if (result is null)
      {
         throw await GetReadingAccessExceptionAsync(loanId, memberId, cancellationToken);
      }

      // An active loan can have no saved place yet.
      return result.Location;
   }

   public async Task SaveBookmarkAsync(
      Guid loanId,
      string memberId,
      string location,
      CancellationToken cancellationToken)
   {
      ArgumentException.ThrowIfNullOrWhiteSpace(location);

      await using var transaction = await dbContext.Database
         .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

      // If two tabs save the first bookmark together, the second request
      // sees the row created by the first and updates it.
      await LockMemberAsync(memberId, cancellationToken);

      var bookId = await ActiveLoansForMember(memberId)
         .Where(loan => loan.Id == loanId)
         .Select(loan => (Guid?)loan.BookId)
         .SingleOrDefaultAsync(cancellationToken);

      if (bookId is null)
      {
         throw await GetReadingAccessExceptionAsync(loanId, memberId, cancellationToken);
      }

      var bookmark = await dbContext.ReadingBookmarks.SingleOrDefaultAsync(
         bookmark => bookmark.MemberId == memberId
            && bookmark.BookId == bookId.Value,
         cancellationToken);

      if (bookmark is null)
      {
         dbContext.ReadingBookmarks.Add(new ReadingBookmark
         {
            MemberId = memberId,
            BookId = bookId.Value,
            Location = location
         });
      }
      else
      {
         bookmark.Location = location;
      }

      await dbContext.SaveChangesAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);
   }

   public async Task<ActiveLoanResponse> ExtendAsync(
   Guid loanId,
   string memberId,
   CancellationToken cancellationToken)
   {
      var now = clock.GetUtcNow();

      var updatedRows = await dbContext.Loans
         .Where(loan => loan.Id == loanId
            && loan.MemberId == memberId
            && loan.ReturnedAt == null
            && loan.DueAt > now
            && loan.ExtendedAt == null)
         .ExecuteUpdateAsync(
            setters => setters
               .SetProperty(loan => loan.ExtendedAt, now)
               .SetProperty(loan => loan.DueAt,
                  loan => loan.DueAt.AddDays(30)),
            cancellationToken);

      if (updatedRows == 1)
      {
         return await dbContext.Loans
            .Where(loan => loan.Id == loanId
               && loan.MemberId == memberId)
            .Select(loan => new ActiveLoanResponse(
               loan.Id,
               loan.BookId,
               loan.Book.Title,
               loan.Book.Author,
               loan.DueAt,
               false))
            .SingleAsync(cancellationToken);
      }

      var existingLoan = await dbContext.Loans
         .Where(loan => loan.Id == loanId
            && loan.MemberId == memberId)
         .Select(loan => new
         {
            loan.ReturnedAt,
            loan.DueAt
         })
         .SingleOrDefaultAsync(cancellationToken);

      if (existingLoan is null)
      {
         throw new KeyNotFoundException(
            "We couldn’t find this loan in your account.");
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
            "This loan has expired and cannot be extended.");
      }

      throw new LoanConflictException(
         "already_extended",
         "You have already extended this loan once.");
   }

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

   private async Task<Exception> GetReadingAccessExceptionAsync(
      Guid loanId,
      string memberId,
      CancellationToken cancellationToken)
   {
      var ownsLoan = await MemberOwnsLoanAsync(loanId, memberId, cancellationToken);

      if (!ownsLoan)
      {
         return new KeyNotFoundException("The loan could not be found.");
      }

      return new LoanConflictException(
         "loan_not_active",
         "Reading access ended because this loan was returned or expired.");
   }

   // Call inside a transaction. SQL Server holds the member's update lock
   // until the transaction commits or rolls back.
   private async Task LockMemberAsync(
      string memberId,
      CancellationToken cancellationToken)
   {
      await dbContext.Users
         .FromSqlInterpolated(
            $"SELECT * FROM [AspNetUsers] WITH (UPDLOCK) WHERE [Id] = {memberId}")
         .AsNoTracking()
         .Select(user => user.Id)
         .SingleAsync(cancellationToken);
   }
}