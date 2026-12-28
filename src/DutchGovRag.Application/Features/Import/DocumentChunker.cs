using System.Text;
using DutchGovRag.Domain.Documents;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>
/// Splits a law or document into chunks along its own structure. A chunk never spans two articles or sections, so every
/// chunk has exactly one citation. One that is too long is split between blocks, never within a sentence.
/// </summary>
public static class DocumentChunker
{
    /// <summary>
    /// Target size of the text in a chunk, in characters: roughly 500 tokens of Dutch.
    /// A single longer block is kept whole.
    /// </summary>
    public const int MaxTextLength = 2000;

    /// <summary>
    /// In bytes of UTF-8. The model that looks for hidden instructions reads the whole article in one prompt, and one byte
    /// is at most one token. The longest article of the Woo and the Awb has about 6,000.
    /// </summary>
    private const int MaxArticleSize = 7000;

    public static IReadOnlyList<DocumentChunk> Split(Law law) =>
        [.. law.Articles.SelectMany(article => Split(law, article))];

    public static IReadOnlyList<DocumentChunk> Split(InternalDocument document) =>
        [.. document.Sections.SelectMany(section =>
        {
            var citation = $"{document.Title}, {section.Heading}";
            return Split(citation, heading: citation, section.Paragraphs, document.Source);
        })];

    private static IEnumerable<DocumentChunk> Split(Law law, Article article)
    {
        var citation = $"{law.Title}, {article.Label}";

        // Repeated in every chunk: "the second paragraph" means little without the law and chapter it belongs to.
        var heading = string.Join('\n',
            [article.Title is null ? citation : $"{citation} ({article.Title})", .. article.Path]);

        return Split(citation, heading, article.Blocks, article.Source);
    }

    private static IEnumerable<DocumentChunk> Split(string citation, string heading, IReadOnlyList<string> blocks, Uri source)
    {
        var chunks = GroupBlocks(blocks).Select(text => new DocumentChunk(citation, $"{heading}\n\n{text}", source));
        var articleText = $"{heading}\n\n{string.Join('\n', blocks)}";

        return Encoding.UTF8.GetByteCount(articleText) > MaxArticleSize
            ? chunks
            : chunks.Select(chunk => chunk with { ArticleText = articleText });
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
