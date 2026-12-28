namespace DutchGovRag.Application.Features.Import;

/// <summary>A piece of a law or document to embed and search, with what is needed to cite it.</summary>
/// <param name="Citation">For example "Algemene wet bestuursrecht, Artikel 3:4".</param>
/// <param name="Text">The citation and headings, followed by the text of (a part of) the article or section.</param>
/// <param name="Source">Link to the article or document.</param>
public sealed record DocumentChunk(string Citation, string Text, Uri Source)
{
    /// <summary>The same with all of the article or section. Equal to <see cref="Text"/> when that is not a part.</summary>
    public string ArticleText { get; init; } = Text;
}
