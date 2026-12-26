using DutchGovRag.Application.Features.WooRequests;

namespace DutchGovRag.Web.BackgroundJobs;

/// <summary>Deletes old requests when the application starts, and then once a day.</summary>
internal sealed partial class DeleteOldWooRequestsService(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<DeleteOldWooRequestsService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), clock);
        do
        {
            await DeleteOldRequestsAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DeleteOldRequestsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<DeleteOldWooRequestsHandler>();

            LogDeleted(await handler.HandleAsync(cancellationToken));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // An exception that leaves a background service stops the whole application.
            LogFailed(exception);
        }
    }

    [LoggerMessage(LogLevel.Information, "Deleted {Count} old Woo requests.")]
    private partial void LogDeleted(int count);

    [LoggerMessage(LogLevel.Error, "Old Woo requests could not be deleted. The application tries again in a day.")]
    private partial void LogFailed(Exception exception);
}
