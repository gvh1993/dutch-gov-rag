namespace DutchGovRag.Web.Assistant;

/// <summary>The answer of the API.</summary>
/// <param name="Found">False when the sources do not contain the answer.</param>
/// <param name="Answer">Text with references such as "[1]" to the sources.</param>
/// <param name="Sources">The articles and documents that the answer refers to.</param>
/// <param name="Model">The language model that wrote the answer.</param>
internal sealed record AssistantAnswer(bool Found, string Answer, IReadOnlyList<AssistantSource> Sources, string? Model);

/// <param name="Number">The number that the answer uses for this source.</param>
/// <param name="Citation">For example "Algemene wet bestuursrecht, Artikel 3:4".</param>
/// <param name="Link">Link to the article or document.</param>
internal sealed record AssistantSource(int Number, string Citation, Uri Link);
