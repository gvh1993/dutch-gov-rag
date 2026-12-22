using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.Api.Features.Search.SearchLaws;

internal sealed record SearchLawsResponse(IReadOnlyList<SearchLawsResponse.Result> Results)
{
    public static SearchLawsResponse From(IEnumerable<SearchResult> results) =>
        new([.. results.Select(result => new Result(
            result.Chunk.Citation, result.Chunk.Source, result.Chunk.Text, Math.Round(result.Similarity, 3)))]);

    internal sealed record Result(string Citation, Uri Source, string Text, double Similarity);
}
