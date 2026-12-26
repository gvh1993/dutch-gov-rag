namespace DutchGovRag.Application.Models;

/// <summary>How much one user may ask of the language model, under <c>RateLimits</c> in the settings.</summary>
public sealed class ModelLimits
{
    /// <summary>
    /// Answers that are written and mails that are read at the same time. Each one keeps the language model busy for
    /// seconds or longer, so the number of requests per minute says little about the load.
    /// </summary>
    public int ModelCallsAtOnce { get; init; } = 1;
}
