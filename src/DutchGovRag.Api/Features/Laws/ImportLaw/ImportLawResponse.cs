using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.Api.Features.Laws.ImportLaw;

internal sealed record ImportLawResponse(string Title, DateOnly ValidFrom, int Articles, int Chunks, int Questions)
{
    public static ImportLawResponse From(ImportLawResult.Imported law) =>
        new(law.Title, law.ValidFrom, law.ArticleCount, law.ChunkCount, law.QuestionCount);
}
