using AwesomeAssertions;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace DutchGovRag.IntegrationTests.Features;

/// <summary>
/// With a real database, because that deletes what belongs to a request. All of it happens in 2023, so requests of other
/// tests are too new to delete.
/// </summary>
[NotInParallel(nameof(DeleteOldWooRequestsTests))]
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class DeleteOldWooRequestsTests(RagApiFactory factory) : IDisposable
{
    private const int DaysAfterReview = 30;

    private static readonly DateTimeOffset SubmittedAt = new(2023, 1, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ReviewedAt = new(2023, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly ReceivedOn = new(2023, 1, 2);
    private static readonly Employee Employee = new("id-1", "Jeroen Jurist");

    private readonly IServiceScope _scope = factory.Services.CreateScope();

    [Test]
    [Arguments(WooRequestStatus.Approved)]
    [Arguments(WooRequestStatus.Rejected)]
    public async Task DeleteOld_GivenReviewThatIsTooOld_ShouldDeleteTheRequestWithItsLogAndProblems(WooRequestStatus status)
    {
        var id = await AddAsync(status);
        var before = await CountRowsAsync(id);

        var deleted = await DeleteOldAsync(ReviewedAt.AddDays(DaysAfterReview).AddSeconds(1));

        before.Should().Be(4, "that is the request, a problem, and two entries in the log");
        deleted.Should().BePositive();
        (await CountRowsAsync(id)).Should().Be(0);
    }

    /// <summary>The period starts with the review, not with the mail.</summary>
    [Test]
    public async Task DeleteOld_GivenReviewWithinThePeriod_ShouldKeepTheRequest()
    {
        var id = await AddAsync(WooRequestStatus.Approved);

        await DeleteOldAsync(ReviewedAt.AddDays(DaysAfterReview));

        (await CountRowsAsync(id)).Should().Be(4);
    }

    /// <summary>The legal period to decide still runs, and nobody would know that there was a request.</summary>
    [Test]
    public async Task DeleteOld_GivenOldRequestThatIsNotReviewed_ShouldKeepIt()
    {
        var id = await AddAsync(WooRequestStatus.ToReview);

        await DeleteOldAsync(ReviewedAt.AddDays(10 * DaysAfterReview));

        (await CountRowsAsync(id)).Should().Be(3);
    }

    public void Dispose() => _scope.Dispose();

    private async Task<Guid> AddAsync(WooRequestStatus status)
    {
        var mail = new IncomingMail("Eva Smit <eva@example.com>", "Verzoek", "Graag ontvang ik de energierekeningen.");
        var proposal = WooRequestProposal.Create(mail, "Eva Smit", ["de energierekeningen"], "2023");
        var request = WooRequest.FromProposal(mail, proposal, "fake-model", ReceivedOn, Employee, SubmittedAt);
        switch (status)
        {
            case WooRequestStatus.Approved:
                request.Approve(new WooRequestDetails("Eva Smit", ["de energierekeningen"], null, ReceivedOn), Employee, ReviewedAt);
                break;
            case WooRequestStatus.Rejected:
                request.Reject("Dubbel", Employee, ReviewedAt);
                break;
        }

        await Store.AddAsync(request, CancellationToken.None);

        return request.Id;
    }

    private Task<int> DeleteOldAsync(DateTimeOffset now) =>
        new DeleteOldWooRequestsHandler(
            Store, Options.Create(new WooRequestRetention { DaysAfterReview = DaysAfterReview }), new FixedClock(now)).HandleAsync(CancellationToken.None);

    /// <summary>In every table, so nothing stays behind.</summary>
    private async Task<long> CountRowsAsync(Guid id)
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            SELECT (SELECT count(*) FROM woo_requests WHERE id = $1)
                 + (SELECT count(*) FROM woo_request_log WHERE request_id = $1)
                 + (SELECT count(*) FROM woo_request_problems WHERE request_id = $1)
            """);
        command.Parameters.Add(new() { Value = id });

        return (long)(await command.ExecuteScalarAsync())!;
    }

    private IWooRequestStore Store => _scope.ServiceProvider.GetRequiredService<IWooRequestStore>();

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
