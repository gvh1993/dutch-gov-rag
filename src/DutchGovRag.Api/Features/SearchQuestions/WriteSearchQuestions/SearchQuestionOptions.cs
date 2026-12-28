using System.ComponentModel.DataAnnotations;

namespace DutchGovRag.Api.Features.SearchQuestions.WriteSearchQuestions;

/// <summary>Whether a model writes questions for the imported texts, under <c>SearchQuestions</c> in the settings.</summary>
internal sealed class SearchQuestionOptions
{
    /// <summary>Off by default: it takes hours without a GPU, and it only helps with a large model (ADR 23).</summary>
    public bool Enabled { get; init; }

    /// <summary>The time between two checks for texts without questions. The first one is when the API starts.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Interval { get; init; } = TimeSpan.FromMinutes(1);
}
