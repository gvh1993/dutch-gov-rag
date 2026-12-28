using DutchGovRag.Application.Features.SearchQuestions;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Api.Features.SearchQuestions.WriteSearchQuestions;

/// <summary>Writes questions for texts that have none, when the API starts and then at a fixed interval.</summary>
internal sealed partial class SearchQuestionService(
    IServiceScopeFactory scopes,
    IOptions<SearchQuestionOptions> options,
    TimeProvider timeProvider,
    ILogger<SearchQuestionService> logger) : BackgroundService
{
    /// <summary>Not every text in the log: there can be thousands.</summary>
    private const int ChunksPerLogMessage = 50;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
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
            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<WriteSearchQuestionsHandler>();

            await foreach (var result in handler.HandleAsync(cancellationToken))
            {
                Log(result);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // An exception that leaves a background service stops the whole API. The next check goes on with the texts that are left.
            LogFailed(exception);
        }
    }

    private void Log(WriteSearchQuestionsResult result)
    {
        switch (result)
        {
            case WriteSearchQuestionsResult.Written { ChunksLeft: var left } when left % ChunksPerLogMessage == 0:
                LogChunksLeft(left);
                break;
            case WriteSearchQuestionsResult.WithoutUsableReply chunk:
                LogWithoutUsableReply(chunk.ChunkId);
                break;
        }
    }

    [LoggerMessage(LogLevel.Information, "Writing questions for search: {ChunksLeft} texts left.")]
    private partial void LogChunksLeft(int chunksLeft);

    [LoggerMessage(LogLevel.Warning, "The model wrote no questions for chunk {ChunkId}. Until it does, search does not use the questions of the other texts either.")]
    private partial void LogWithoutUsableReply(long chunkId);

    [LoggerMessage(LogLevel.Error, "Writing questions for search stopped. The next check goes on with the texts that are left.")]
    private partial void LogFailed(Exception exception);
}
