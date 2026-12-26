namespace DutchGovRag.Api.Features.Laws.RefreshLaws;

internal static class LawRefreshExtensions
{
    /// <summary>Keeps the imported laws up to date in the background.</summary>
    public static void AddLawRefresh(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<LawRefreshOptions>().BindConfiguration("LawRefresh").ValidateDataAnnotations().ValidateOnStart();
        builder.Services.AddHostedService<LawRefreshService>();
    }
}
