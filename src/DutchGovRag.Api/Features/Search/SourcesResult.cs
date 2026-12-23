using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.Api.Features.Search;

/// <summary>What the MCP tools return. Separate from the response of <c>GET /search</c>, so each can change without the other.</summary>
internal sealed record SourcesResult(IReadOnlyList<SourcesResult.Source> Sources)
{
    public static SourcesResult From(IEnumerable<DocumentChunk> chunks) =>
        new([.. chunks.Select(chunk => new Source(chunk.Citation, chunk.Source.AbsoluteUri, chunk.Text))]);

    internal sealed record Source(string Citation, string Link, string Text);
}
