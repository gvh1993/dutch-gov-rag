using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>
/// Collects what the language model may read for an answer. Search finds a part of a long article, but the model gets the
/// whole article: half of it can give a wrong answer (ADR 24).
/// </summary>
internal static class SourceCollector
{
    /// <summary>
    /// In characters. Ten normal articles fit. When a prompt is too long for the model, Ollama silently drops the start,
    /// which is where the instructions are.
    /// </summary>
    private const int MaxLength = 22_000;

    /// <summary>Lower, because text with many numbers or rare characters takes more tokens than normal text.</summary>
    private const int MaxLengthWithWholeArticles = 16_000;

    /// <summary>
    /// Takes the parts that search found, the best first, and then uses the space that is left to make the articles whole.
    /// So a long article never takes the place of another result.
    /// </summary>
    public static IReadOnlyList<DocumentChunk> Collect(IReadOnlyList<SearchResult> results)
    {
        var parts = TakeWhatFits(results);
        var spaceLeft = MaxLengthWithWholeArticles - parts.Sum(part => part.Text.Length);

        var sources = new List<DocumentChunk>();
        foreach (var article in parts.GroupBy(part => (part.Citation, part.ArticleText, part.Source.AbsoluteUri)))
        {
            var extraLength = article.Key.ArticleText.Length - article.Sum(part => part.Text.Length);
            if (extraLength == 0 || extraLength <= spaceLeft)
            {
                sources.Add(article.First() with { Text = article.Key.ArticleText });
                spaceLeft -= extraLength;
            }
            else
            {
                sources.AddRange(article);
            }
        }

        return sources;
    }

    /// <summary>Takes the closest texts until the next one is too much. Always takes the first one.</summary>
    private static List<DocumentChunk> TakeWhatFits(IReadOnlyList<SearchResult> results)
    {
        var parts = new List<DocumentChunk>();
        var length = 0;
        foreach (var part in results.Select(result => result.Chunk))
        {
            length += part.Text.Length;
            if (parts.Count > 0 && length > MaxLength)
            {
                break;
            }

            parts.Add(part);
        }

        return parts;
    }
}
