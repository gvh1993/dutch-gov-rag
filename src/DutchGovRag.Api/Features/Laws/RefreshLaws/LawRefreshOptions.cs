using System.ComponentModel.DataAnnotations;

namespace DutchGovRag.Api.Features.Laws.RefreshLaws;

/// <summary>When the imported laws are compared with the public source, under <c>LawRefresh</c> in the settings.</summary>
internal sealed class LawRefreshOptions
{
    /// <summary>Turn it off to work without internet.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>The time between two checks. The first one is when the API starts.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "30.00:00:00")]
    public TimeSpan Interval { get; init; } = TimeSpan.FromHours(6);
}
