using DutchGovRag.Application.Features.SearchQuestions;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Api.Features.SearchQuestions.WriteSearchQuestions;

/// <summary>Writes questions for texts that have none, when the API starts and then at a fixed interval.</summary>
internal sealed partial class SearchQuestionService(
    IServiceScopeFactory scopes,
    IOptions<SearchQuestionSettings> settings,
    IOptions<SearchQuestionOptions> options,
    TimeProvider timeProvider,
    ILogger<SearchQuestionService> logger) : BackgroundService
{
    /// <summary>Not every text in the log: there can be thousands.</summary>
    private const int ChunksPerLogMessage = 50;

    /// <summary>The model mostly gives the same reply to the same text, so trying again soon only keeps it busy.</summary>
    private static readonly TimeSpan TimeUntilRetry = TimeSpan.FromHours(1);

    /// <summary>The chunks for which it went wrong. They wait, so the others can go on.</summary>
    private readonly HashSet<long> _skipped = [];

    private long _lastRetry = timeProvider.GetTimestamp();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(options.Value.Interval, timeProvider);
        do
        {
            await WriteAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task WriteAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (await WriteNextAsync(cancellationToken))
            {
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // For example a database that is away. An exception that leaves a background service stops the whole API.
            LogStopped(exception);
        }
    }

    /// <returns>Whether to go on with the next text now, and not at the next check.</returns>
    private async Task<bool> WriteNextAsync(CancellationToken cancellationToken)
    {
        if (timeProvider.GetElapsedTime(_lastRetry) >= TimeUntilRetry)
        {
            _skipped.Clear();
            _lastRetry = timeProvider.GetTimestamp();
        }

        await using var scope = scopes.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<WriteSearchQuestionsHandler>();

        switch (await handler.HandleAsync(_skipped, cancellationToken))
        {
            case WriteSearchQuestionsResult.Written { ChunksLeft: var left }:
                if (left % ChunksPerLogMessage == 0)
                {
                    LogChunksLeft(left);
                }

                return true;
            case WriteSearchQuestionsResult.WithoutUsableReply { ChunkId: var id }:
                _skipped.Add(id);
                LogWithoutUsableReply(id);
                return true;
            case WriteSearchQuestionsResult.Failed { Exception: HttpRequestException { StatusCode: null } exception }:
                // The model cannot be reached, so nothing is wrong with this text.
                LogStopped(exception);
                return false;
            case WriteSearchQuestionsResult.Failed { ChunkId: var id, Exception: var exception }:
                // Wait for the next check: when something is wrong with the model, the other texts would fail too.
                _skipped.Add(id);
                LogFailed(exception, id);
                return false;
            default:
                return false;
        }
    }

    [LoggerMessage(LogLevel.Information, "Writing questions for search: {ChunksLeft} texts left.")]
    private partial void LogChunksLeft(int chunksLeft);

    [LoggerMessage(LogLevel.Warning, "The model wrote no questions for chunk {ChunkId}. It tries again within an hour. Until then, search does not use the questions of the other texts either.")]
    private partial void LogWithoutUsableReply(long chunkId);

    [LoggerMessage(LogLevel.Error, "Writing questions for chunk {ChunkId} failed. The next check goes on with the other texts, and tries this one again within an hour.")]
    private partial void LogFailed(Exception exception, long chunkId);

    [LoggerMessage(LogLevel.Error, "Writing questions for search stopped. The next check goes on with the texts that are left.")]
    private partial void LogStopped(Exception exception);
}
