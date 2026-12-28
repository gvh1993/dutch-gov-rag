using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>
/// Collects what the language model may read for an answer. Search finds a part of a long article, but the model gets the
/// whole article: half of it can give a wrong answer (ADR 24).
/// </summary>
public sealed class SourceCollector(IChunkSearch chunkSearch)
{
    /// <summary>
    /// In characters. Ten normal articles fit. When a prompt is too long for the model, Ollama silently drops the start,
    /// which is where the instructions are.
    /// </summary>
    private const int MaxLength = 22_000;

    /// <summary>Goes from the best result to the worst until the next one does not fit. Always takes the first one.</summary>
    public async Task<IReadOnlyList<DocumentChunk>> CollectAsync(
        IReadOnlyList<SearchResult> results, Reader reader, CancellationToken cancellationToken)
    {
        var sources = new List<DocumentChunk>();
        var wholeArticles = new HashSet<(string Citation, Uri Source)>();
        var spaceLeft = MaxLength;

        foreach (var part in results.Select(result => result.Chunk))
        {
            var article = (part.Citation, part.Source);
            if (wholeArticles.Contains(article))
            {
                continue;
            }

            var source = await ReadWholeArticleAsync(part, reader, cancellationToken);
            if (source.Text.Length <= spaceLeft)
            {
                wholeArticles.Add(article);
            }
            else
            {
                // A very long article. The part that search found is better than nothing.
                source = part;
            }

            if (sources.Count > 0 && source.Text.Length > spaceLeft)
            {
                break;
            }

            sources.Add(source);
            spaceLeft -= source.Text.Length;
        }

        return sources;
    }

    private async Task<DocumentChunk> ReadWholeArticleAsync(DocumentChunk part, Reader reader, CancellationToken cancellationToken)
    {
        var sameCitation = await chunkSearch.FindByCitationAsync(part.Citation, reader, cancellationToken);

        // Two documents can have the same title and heading, but not the same link.
        var parts = sameCitation.Where(chunk => chunk.Source == part.Source).ToList();

        // Nothing is left when a new import has removed the article since the search.
        return parts.Count == 0 ? part : DocumentChunker.Join(parts);
    }
}
