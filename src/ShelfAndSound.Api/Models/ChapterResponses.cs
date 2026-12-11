namespace ShelfAndSound.Api.Models;

// Used when listing a book's chapters in reading order.
public record ChapterSummaryResponse(int ChapterNumber, string Title);

// Used when the reader opens a chapter to read its text.
public record ChapterDetailResponse(int ChapterNumber, string Title, string Text);