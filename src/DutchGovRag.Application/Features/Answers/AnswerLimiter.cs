using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>
/// Limits the answers that are being written for each user separately, so one user cannot keep the language model busy
/// for everyone. The counts are kept in memory: every host, and every instance of it, counts for itself.
/// </summary>
public sealed class AnswerLimiter(IOptions<AnswerLimits> limits) : IDisposable
{
    // No queue: a waiting request would time out, and a clear refusal is better than a silent wait.
    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(readerId =>
        RateLimitPartition.GetConcurrencyLimiter(readerId, _ => new ConcurrencyLimiterOptions
        {
            PermitLimit = limits.Value.AnswersAtOnce,
        }));

    /// <returns>A lease to dispose when the answer is ready. Check whether it is acquired before asking the model.</returns>
    public RateLimitLease Acquire(string readerId) => _limiter.AttemptAcquire(readerId);

    public void Dispose() => _limiter.Dispose();
}
