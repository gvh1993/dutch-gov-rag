using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>
/// Splits a law into chunks along its own structure. A chunk never spans two articles, so every chunk has exactly
/// one citation. An article that is too long is split between blocks, never within a sentence.
/// </summary>
public static class DocumentChunker
{
    /// <summary>
    /// Target size of the article text in a chunk, in characters: roughly 500 tokens of Dutch.
    /// A single longer block is kept whole.
    /// </summary>
    public const int MaxTextLength = 2000;

    public static IReadOnlyList<DocumentChunk> Split(Law law) =>
        [.. law.Articles.SelectMany(article => Split(law, article))];

    private static IEnumerable<DocumentChunk> Split(Law law, Article article)
    {
        var citation = $"{law.Title}, {article.Label}";

        // Repeated in every chunk: "the second paragraph" means little without the law and chapter it belongs to.
        var heading = string.Join('\n',
            [article.Title is null ? citation : $"{citation} ({article.Title})", .. article.Path]);

        return GroupBlocks(article.Blocks)
            .Select(text => new DocumentChunk(citation, $"{heading}\n\n{text}", article.Source));
    }

    private static IEnumerable<string> GroupBlocks(IReadOnlyList<string> blocks)
    {
        var group = new List<string>();
        var length = 0;

        foreach (var block in blocks)
        {
            if (group.Count > 0 && length + 1 + block.Length > MaxTextLength)
            {
                yield return string.Join('\n', group);
                group.Clear();
                length = 0;
            }

            length += block.Length + (group.Count > 0 ? 1 : 0);
            group.Add(block);
        }

        if (group.Count > 0)
        {
            yield return string.Join('\n', group);
        }
    }
}
