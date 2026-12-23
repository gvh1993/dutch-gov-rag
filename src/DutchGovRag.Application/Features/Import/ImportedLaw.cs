namespace DutchGovRag.Application.Features.Import;

/// <summary>Summary of an imported law. <c>QuestionCount</c> is 0 unless <see cref="ImportOptions.WriteQuestions"/> is on.</summary>
public sealed record ImportedLaw(string Title, DateOnly ValidFrom, int ArticleCount, int ChunkCount, int QuestionCount);
