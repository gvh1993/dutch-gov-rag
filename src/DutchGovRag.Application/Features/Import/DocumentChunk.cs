namespace DutchGovRag.Application.Features.Import;

/// <summary>A piece of law text to embed and search, with what is needed to cite it.</summary>
/// <param name="Citation">For example "Algemene wet bestuursrecht, Artikel 3:4".</param>
/// <param name="Text">The citation and headings, followed by the text of (a part of) the article.</param>
/// <param name="Source">Public link to the article.</param>
public sealed record DocumentChunk(string Citation, string Text, Uri Source);
