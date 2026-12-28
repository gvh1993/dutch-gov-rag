namespace DutchGovRag.Application.Features.SearchQuestions;

/// <summary>Whether the assistant uses questions in plain language, under <c>SearchQuestions</c> in the settings of every host.</summary>
public sealed class SearchQuestionSettings
{
    /// <summary>
    /// When true, a model writes questions for the imported texts, search looks at them, and an answer gets more texts.
    /// One setting for all three, because they only help together. Off by default: it takes hours without a GPU, and it
    /// only helps with a large model (ADR 23).
    /// </summary>
    public bool Enabled { get; init; }
}
