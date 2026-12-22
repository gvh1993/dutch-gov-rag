namespace DutchGovRag.Application.Features.Answers;

/// <param name="Number">The number that the answer uses for this source.</param>
/// <param name="Citation">For example "Algemene wet bestuursrecht, Artikel 3:4".</param>
/// <param name="Link">Public link to the article.</param>
public sealed record AnswerSource(int Number, string Citation, Uri Link);
