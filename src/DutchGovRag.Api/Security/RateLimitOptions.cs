using System.ComponentModel.DataAnnotations;

namespace DutchGovRag.Api.Security;

/// <summary>How much one user may ask of the API, under <c>RateLimits</c> in the settings.</summary>
internal sealed class RateLimitOptions
{
    /// <summary>All requests together. High enough for a person and for the evals on a fast GPU.</summary>
    [Range(1, int.MaxValue)]
    public int RequestsPerMinute { get; init; } = 60;

    /// <summary>
    /// Answers that are being written at the same time. An answer keeps the language model busy for seconds or longer,
    /// so the number of requests per minute says little about the load.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int AnswersAtOnce { get; init; } = 1;
}
