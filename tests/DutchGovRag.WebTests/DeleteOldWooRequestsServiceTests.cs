using AwesomeAssertions;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.WooRequests;
using DutchGovRag.Web.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DutchGovRag.WebTests;

public class DeleteOldWooRequestsServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Service_GivenFailingDatabase_ShouldKeepRunningAndTryAgainTheNextDay()
    {
        var store = new FailingStore();
        var clock = new ManualClock(Now);
        await using var services = new ServiceCollection()
            .AddSingleton<IWooRequestStore>(store)
            .AddSingleton<TimeProvider>(clock)
            .AddSingleton(Options.Create(new WooRequestRetention { DaysAfterReview = 365 }))
            .AddTransient<DeleteOldWooRequestsHandler>()
            .BuildServiceProvider();
        using var service = new DeleteOldWooRequestsService(
            services.GetRequiredService<IServiceScopeFactory>(), clock, NullLogger<DeleteOldWooRequestsService>.Instance);

        await service.StartAsync(CancellationToken.None);
        await store.WaitForDeletionAsync();
        clock.TickAfterADay();
        await store.WaitForDeletionAsync();
        await service.StopAsync(CancellationToken.None);

        store.Moments.Should().Equal(new DateTimeOffset(2025, 12, 26, 12, 0, 0, TimeSpan.Zero), new DateTimeOffset(2025, 12, 27, 12, 0, 0, TimeSpan.Zero));
        clock.Period.Should().Be(TimeSpan.FromDays(1));
    }

    private sealed class FailingStore : IWooRequestStore
    {
        private readonly SemaphoreSlim _deletions = new(0);

        public List<DateTimeOffset> Moments { get; } = [];

        public async Task WaitForDeletionAsync() =>
            (await _deletions.WaitAsync(TimeSpan.FromSeconds(10))).Should().BeTrue("the service should ask to delete old requests");

        public Task<int> DeleteReviewedBeforeAsync(DateTimeOffset moment, CancellationToken cancellationToken)
        {
            Moments.Add(moment);
            _deletions.Release();

            throw new TimeoutException("The database does not answer.");
        }

        public Task AddAsync(WooRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<WooRequest?> FindAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<WooRequestSummary>> ListAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    /// <summary>A clock with one timer, that only runs when the test says so.</summary>
    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        private Action _tick = () => { };

        public TimeSpan Period { get; private set; }

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Period = period;
            _tick = () => callback(state);

            return new NoTimer();
        }

        public void TickAfterADay()
        {
            _now = _now.AddDays(1);
            _tick();
        }

        private sealed class NoTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
