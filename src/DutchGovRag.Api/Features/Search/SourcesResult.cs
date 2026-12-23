using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.Api.Features.Search;

/// <summary>What the MCP tools return. Separate from the response of <c>GET /search</c>, so each can change without the other.</summary>
internal sealed record SourcesResult(IReadOnlyList<SourcesResult.Source> Sources)
{
    public static SourcesResult From(IEnumerable<DocumentChunk> chunks) =>
        new([.. chunks.Select(chunk => new Source(chunk.Citation, chunk.Source.AbsoluteUri, chunk.Text))]);

    /// <summary>
    /// Puts the parts of a long article or section back together. Different documents can have the same citation: those
    /// stay separate, each with its own link, so a model does not read them as one text.
    /// </summary>
    public static SourcesResult Combine(IEnumerable<DocumentChunk> chunks) =>
        new([.. chunks.GroupBy(chunk => (chunk.Citation, chunk.Source.AbsoluteUri)).Select(parts => new Source(
            parts.Key.Citation, parts.Key.AbsoluteUri, string.Join("\n\n", parts.Select(part => part.Text))))]);

    internal sealed record Source(string Citation, string Link, string Text);
}
