using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DutchGovRag.IntegrationTests.Features;

/// <summary>The use cases with a real database. There is no endpoint: the web application calls these handlers.</summary>
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class WooRequestTests(RagApiFactory factory) : IDisposable
{
    private const string Reply = """
        { "applicant": "Eva Smit", "requestedInformation": ["de energierekeningen", "de contracten"], "period": "2024", "kind": "woo-verzoek" }
        """;

    private readonly List<IServiceScope> _scopes = [];

    private static readonly DateOnly ReceivedOn = new(2026, 9, 1);
    private static readonly Employee Employee = new("id-1", "Jeroen Jurist");
    private static readonly WooRequestDetails Details = new("Eva Smit", ["de energierekeningen"], "2023", ReceivedOn);

    [Test]
    public async Task Submit_GivenRequest_ShouldStoreTheProposalForAReview()
    {
        var id = await SubmitAsync();

        var request = await GetAsync(id);

        request.Status.Should().Be(WooRequestStatus.ToReview);
        request.Mail.Sender.Should().Be("Eva Smit <eva@example.com>");
        request.Mail.Subject.Should().BeEmpty();
        request.Mail.Body.Should().Be("Graag ontvang ik de energierekeningen en de contracten.");
        request.Applicant.Should().Be("Eva Smit");
        request.RequestedInformation.Should().Equal("de energierekeningen", "de contracten");
        request.Period.Should().BeNull();
        request.Problems.Should().Equal(new ProposalProblem(ProposalField.Period, ProblemReason.NotInMail));
        request.Model.Should().Be("fake-model");
        request.Deadline.Date.Should().Be(new DateOnly(2026, 9, 29));
        request.Log.Should().ContainSingle().Which.By.Should().Be(Employee);
    }

    /// <summary>Otherwise it looks like a request without a proposal, and nobody is warned that an AI chose the values.</summary>
    [Test]
    public async Task Submit_GivenProviderThatDoesNotNameItsModel_ShouldStillSayThatAModelReadIt()
    {
        var result = await CreateSubmitHandler(Reply, model: null).HandleAsync(CreateMail(), ReceivedOn, Employee, CancellationToken.None);

        (await GetAsync(result.Should().BeOfType<SubmitMailResult.Submitted>().Subject.Id)).Model.Should().Be("unknown");
    }

    [Test]
    public async Task Submit_GivenOtherMail_ShouldStoreNothingUntilTheEmployeeWantsIt()
    {
        var mail = new IncomingMail("Eva Smit <eva@example.com>", $"Klacht {Guid.NewGuid()}", "Ik ben niet tevreden.");
        var handler = CreateSubmitHandler("""{ "applicant": "", "requestedInformation": [], "period": "", "kind": "anders" }""");

        var refused = await handler.HandleAsync(mail, ReceivedOn, Employee, CancellationToken.None);
        var afterRefusal = await Get<ListWooRequestsHandler>().HandleAsync(CancellationToken.None);
        var submitted = await handler.HandleWithoutModelAsync(mail, ReceivedOn, Employee, CancellationToken.None);

        refused.Should().BeOfType<SubmitMailResult.OtherMail>();
        afterRefusal.Should().NotContain(request => request.Subject == mail.Subject);
        var request = await GetAsync(submitted.Should().BeOfType<SubmitMailResult.Submitted>().Subject.Id);
        request.Applicant.Should().BeNull();
        request.Model.Should().BeNull();
    }

    [Test]
    public async Task Approve_GivenCorrections_ShouldStoreThemWithTheLogInOrder()
    {
        var id = await SubmitAsync();

        var result = await ApproveAsync(id);

        result.Should().BeOfType<ReviewResult.Done>();
        var request = await GetAsync(id);
        request.Status.Should().Be(WooRequestStatus.Approved);
        request.RequestedInformation.Should().Equal("de energierekeningen");
        request.Period.Should().Be("2023");
        request.Log.Select(entry => (entry.Number, entry.Action, entry.Field, entry.OldValue, entry.NewValue)).Should().Equal(
            (1, WooRequestAction.Submitted, null, null, null),
            (2, WooRequestAction.Corrected, WooRequestField.RequestedInformation, "de energierekeningen\nde contracten", "de energierekeningen"),
            (3, WooRequestAction.Corrected, WooRequestField.Period, null, "2023"),
            (4, WooRequestAction.Approved, null, null, null));
    }

    [Test]
    public async Task Reject_GivenReason_ShouldStoreIt()
    {
        var id = await SubmitAsync();

        var result = await RejectAsync(id);

        result.Should().BeOfType<ReviewResult.Done>();
        var request = await GetAsync(id);
        request.Status.Should().Be(WooRequestStatus.Rejected);
        request.Log[^1].Reason.Should().Be("Dubbel");
    }

    [Test]
    public async Task Review_GivenEmployeesAtTheSameTime_ShouldOnlyAcceptOne()
    {
        var id = await SubmitAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(number => number % 2 == 0 ? ApproveAsync(id) : RejectAsync(id)));

        results.OfType<ReviewResult.Done>().Should().ContainSingle();
        results.OfType<ReviewResult.AlreadyReviewed>().Should().HaveCount(9);
        (await GetAsync(id)).Log.Where(entry => entry.Action is WooRequestAction.Approved or WooRequestAction.Rejected).Should().ContainSingle();
    }

    /// <summary>The same, but with a second employee who is always just in time.</summary>
    [Test]
    public async Task Save_GivenReviewByAnotherInTheMeantime_ShouldKeepTheFirst()
    {
        var id = await SubmitAsync();
        var store = Get<IWooRequestStore>();
        var request = await store.FindAsync(id, CancellationToken.None);

        await RejectAsync(id);
        request!.Approve(Details, Employee, DateTimeOffset.UtcNow);
        var saved = await store.TrySaveChangesAsync(CancellationToken.None);

        saved.Should().BeFalse();
        (await store.FindAsync(id, CancellationToken.None))!.Status.Should().Be(WooRequestStatus.Rejected);
    }

    [Test]
    public async Task Review_GivenUnknownRequest_ShouldNotFindIt()
    {
        (await ApproveAsync(Guid.NewGuid())).Should().BeOfType<ReviewResult.NotFound>();
        (await RejectAsync(Guid.NewGuid())).Should().BeOfType<ReviewResult.NotFound>();
        (await Get<GetWooRequestHandler>().HandleAsync(Guid.NewGuid(), CancellationToken.None)).Should().BeOfType<GetWooRequestResult.NotFound>();
    }

    [Test]
    public async Task List_GivenRequests_ShouldStartWithTheNearestDeadlineToReview()
    {
        var rejected = await SubmitAsync(new DateOnly(2023, 1, 1));
        var approved = await SubmitAsync(new DateOnly(2023, 1, 2));
        var later = await SubmitAsync(new DateOnly(2023, 1, 4));
        var first = await SubmitAsync(new DateOnly(2023, 1, 3));
        await RejectAsync(rejected);
        await ApproveAsync(approved);

        var list = await Get<ListWooRequestsHandler>().HandleAsync(CancellationToken.None);

        Guid[] mine = [first, later, approved, rejected];
        list.Where(request => mine.Contains(request.Id)).Select(request => request.Id).Should().Equal(mine);
        list.Single(request => request.Id == first).Should().Be(
            new WooRequestSummary(first, "Eva Smit", "", new DateOnly(2023, 1, 3), WooRequestStatus.ToReview));
    }

    /// <summary>The sender of a mail can use these characters.</summary>
    [Test]
    [Arguments('\0')]
    [Arguments('\uD83D')]
    public async Task Submit_GivenCharacterThatPostgresRefuses_ShouldReplaceIt(char character)
    {
        var mail = new IncomingMail($"{character}", $"{character}", $"Graag{character} alles.");

        var result = await CreateSubmitHandler(Reply).HandleWithoutModelAsync(mail, ReceivedOn, Employee, CancellationToken.None);

        var request = await GetAsync(result.Should().BeOfType<SubmitMailResult.Submitted>().Subject.Id);
        request.Mail.Sender.Should().Be("\uFFFD", "a mail without a sender could not be read again");
        request.Mail.Body.Should().Be("Graag\uFFFD alles.");
    }

    public void Dispose() => _scopes.ForEach(scope => scope.Dispose());

    private static IncomingMail CreateMail() =>
        new("Eva Smit <eva@example.com>", "", "Graag ontvang ik de energierekeningen en de contracten.");

    private async Task<Guid> SubmitAsync(DateOnly? receivedOn = null)
    {
        var result = await CreateSubmitHandler(Reply).HandleAsync(CreateMail(), receivedOn ?? ReceivedOn, Employee, CancellationToken.None);

        return result.Should().BeOfType<SubmitMailResult.Submitted>().Subject.Id;
    }

    private SubmitMailHandler CreateSubmitHandler(string reply, string? model = FakeChatClient.Model)
    {
        var chatClient = new FixedChatClient(reply, model);
        var reader = new ReadMailHandler(chatClient, new HiddenInstructionDetector(chatClient), new ModelLimiter(Options.Create(new ModelLimits())));

        return new SubmitMailHandler(reader, Get<IWooRequestStore>(), TimeProvider.System);
    }

    private async Task<WooRequest> GetAsync(Guid id) =>
        (await Get<GetWooRequestHandler>().HandleAsync(id, CancellationToken.None)).Should().BeOfType<GetWooRequestResult.Found>().Subject.Request;

    private Task<ReviewResult> ApproveAsync(Guid id) => Get<ApproveWooRequestHandler>().HandleAsync(id, Details, Employee, CancellationToken.None);

    private Task<ReviewResult> RejectAsync(Guid id) => Get<RejectWooRequestHandler>().HandleAsync(id, "Dubbel", Employee, CancellationToken.None);

    /// <summary>In a scope of its own, like a request of a browser.</summary>
    private T Get<T>()
        where T : notnull
    {
        var scope = factory.Services.CreateScope();
        _scopes.Add(scope);

        return scope.ServiceProvider.GetRequiredService<T>();
    }

    private sealed class FixedChatClient(string reply, string? model) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(FakeInstructionCheck.TryReply(messages)
                ?? new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)) { ModelId = model });

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
