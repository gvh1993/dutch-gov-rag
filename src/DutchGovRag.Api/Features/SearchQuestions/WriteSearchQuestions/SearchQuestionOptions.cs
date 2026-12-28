using System.ComponentModel.DataAnnotations;

namespace DutchGovRag.Api.Features.SearchQuestions.WriteSearchQuestions;

/// <summary>When the API writes questions, under <c>SearchQuestions</c> in the settings. Whether it does is in <c>SearchQuestionSettings</c>.</summary>
internal sealed class SearchQuestionOptions
{
    /// <summary>The time between two checks for texts without questions. The first one is when the API starts.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Interval { get; init; } = TimeSpan.FromMinutes(1);
}
