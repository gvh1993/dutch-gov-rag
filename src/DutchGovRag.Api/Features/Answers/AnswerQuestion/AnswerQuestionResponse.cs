using DutchGovRag.Application.Features.Answers;

namespace DutchGovRag.Api.Features.Answers.AnswerQuestion;

/// <param name="Found">False when the imported laws do not answer the question; there are no sources then.</param>
/// <param name="Answer">Text in Dutch, with references such as "[1]" to the sources.</param>
/// <param name="Sources">The articles that the answer refers to.</param>
/// <param name="Model">The language model that wrote the answer, or null when nothing was found.</param>
internal sealed record AnswerQuestionResponse(
    bool Found, string Answer, IReadOnlyList<AnswerQuestionResponse.Source> Sources, string? Model)
{
    private const string NotFound = "Dat weet ik niet. Ik kan het antwoord niet vinden in de geïmporteerde bronnen.";

    public static AnswerQuestionResponse From(Answer? answer) => answer is null
        ? new(false, NotFound, [], Model: null)
        : new(
            true,
            answer.Text,
            [.. answer.Sources.Select(source => new Source(source.Number, source.Citation, source.Link))],
            answer.Model);

    internal sealed record Source(int Number, string Citation, Uri Link);
}
