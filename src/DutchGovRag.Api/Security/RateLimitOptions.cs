using System.ComponentModel.DataAnnotations;

namespace DutchGovRag.Api.Security;

/// <summary>How much one user may ask of the API, under <c>RateLimits</c> in the settings.</summary>
internal sealed class RateLimitOptions
{
    /// <summary>All requests together. High enough for a person and for the evals on a fast GPU.</summary>
    [Range(1, int.MaxValue)]
    public int RequestsPerMinute { get; init; } = 60;
}
