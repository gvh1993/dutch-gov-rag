using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Api.Features.Laws.RefreshLaws;

/// <summary>Refreshes the imported laws when the API starts, and then at a fixed interval.</summary>
internal sealed partial class LawRefreshService(
    IServiceScopeFactory scopes,
    IOptions<LawRefreshOptions> options,
    TimeProvider timeProvider,
    ILogger<LawRefreshService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(options.Value.Interval, timeProvider);
        do
        {
            await RefreshAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<RefreshLawsHandler>();

            await foreach (var result in handler.HandleAsync(cancellationToken))
            {
                Log(result);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // An exception that leaves a background service stops the whole API. The next check tries again.
            LogRefreshFailed(exception);
        }
    }

    private void Log(RefreshLawResult result)
    {
        switch (result)
        {
            case RefreshLawResult.Refreshed law:
                LogRefreshed(law.Id, law.Title, law.ValidFrom, law.ChunkCount);
                break;
            case RefreshLawResult.Unchanged:
                LogUnchanged(result.Id);
                break;
            case RefreshLawResult.NotInForce:
                LogNotInForce(result.Id);
                break;
            case RefreshLawResult.WithoutArticles:
                LogWithoutArticles(result.Id);
                break;
            case RefreshLawResult.Unknown:
                LogUnknown(result.Id);
                break;
            case RefreshLawResult.Failed law:
                LogFailed(law.Exception, law.Id);
                break;
        }
    }

    [LoggerMessage(LogLevel.Information, "Law {Id} ({Title}) has a new text, in force from {ValidFrom:yyyy-MM-dd}. Stored {ChunkCount} chunks.")]
    private partial void LogRefreshed(BwbId id, string title, DateOnly validFrom, int chunkCount);

    [LoggerMessage(LogLevel.Debug, "Law {Id} has not changed.")]
    private partial void LogUnchanged(BwbId id);

    [LoggerMessage(LogLevel.Warning, "Law {Id} is not in force today, so its text is not used for answers.")]
    private partial void LogNotInForce(BwbId id);

    [LoggerMessage(LogLevel.Warning, "The version of law {Id} that is in force has no articles that can be read. The stored text stays, and may be outdated.")]
    private partial void LogWithoutArticles(BwbId id);

    [LoggerMessage(LogLevel.Warning, "The public source does not know law {Id} any more. The stored text stays, and may be outdated.")]
    private partial void LogUnknown(BwbId id);

    [LoggerMessage(LogLevel.Error, "Law {Id} could not be refreshed. The stored text stays, and the next check tries again.")]
    private partial void LogFailed(Exception exception, BwbId id);

    [LoggerMessage(LogLevel.Error, "The laws could not be refreshed. The next check tries again.")]
    private partial void LogRefreshFailed(Exception exception);
}
