using AwesomeAssertions;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.UnitTests.WooRequests;

public class WooRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly ReceivedOn = new(2026, 9, 1);
    private static readonly Employee Employee = new("id-1", "Jeroen Jurist");
    private static readonly IncomingMail Mail = new("Eva Smit <eva@example.com>", "Verzoek", "Graag ontvang ik de energierekeningen over 2023.");

    [Test]
    public void FromProposal_GivenProposal_ShouldWaitForAReview()
    {
        var request = Propose();

        request.Status.Should().Be(WooRequestStatus.ToReview);
        request.Applicant.Should().Be("Eva Smit");
        request.RequestedInformation.Should().Equal("de energierekeningen");
        request.Period.Should().BeNull();
        request.Problems.Should().Equal(new ProposalProblem(ProposalField.Period, ProblemReason.NotInMail));
        request.Deadline.Date.Should().Be(new DateOnly(2026, 9, 29));
        Describe(request).Should().Equal("1 Submitted");
    }

    [Test]
    public void WithoutProposal_GivenMail_ShouldLeaveEverythingToTheEmployee()
    {
        var request = WooRequest.WithoutProposal(Mail, ReceivedOn, Employee, Now);

        request.Applicant.Should().BeNull();
        request.RequestedInformation.Should().BeEmpty();
        request.Model.Should().BeNull();
        request.Status.Should().Be(WooRequestStatus.ToReview);
    }

    [Test]
    public void Approve_GivenSameValues_ShouldOnlyLogTheApproval()
    {
        var request = Propose();

        request.Approve(new WooRequestDetails(" Eva Smit ", ["de energierekeningen", " "], " ", ReceivedOn), Employee, Now);

        request.Status.Should().Be(WooRequestStatus.Approved);
        Describe(request).Should().Equal("1 Submitted", "2 Approved");
    }

    [Test]
    public void Approve_GivenCorrections_ShouldKeepOldAndNewValues()
    {
        var request = Propose();
        var approver = new Employee("id-2", "Anna Archivaris");

        request.Approve(
            new WooRequestDetails("E. Smit", ["de energierekeningen", "de contracten"], "2023", new DateOnly(2026, 8, 31)), approver, Now.AddDays(1));

        request.Applicant.Should().Be("E. Smit");
        request.RequestedInformation.Should().Equal("de energierekeningen", "de contracten");
        request.Period.Should().Be("2023");
        request.Deadline.Date.Should().Be(new DateOnly(2026, 9, 28), "it belongs to the corrected day of receipt");
        Describe(request).Should().Equal(
            "1 Submitted",
            "2 Corrected Applicant: Eva Smit > E. Smit",
            "3 Corrected RequestedInformation: de energierekeningen > de energierekeningen\nde contracten",
            "4 Corrected Period:  > 2023",
            "5 Corrected ReceivedOn: 2026-09-01 > 2026-08-31",
            "6 Approved");
        request.Log[0].By.Should().Be(Employee);
        request.Log.Skip(1).Should().OnlyContain(entry => entry.By == approver && entry.At == Now.AddDays(1));
    }

    [Test]
    public void Reject_GivenReason_ShouldLogItAndKeepTheProposal()
    {
        var request = Propose();

        request.Reject(" Dit is een klacht. ", Employee, Now);

        request.Status.Should().Be(WooRequestStatus.Rejected);
        request.Applicant.Should().Be("Eva Smit");
        request.Log[^1].Reason.Should().Be("Dit is een klacht.");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void Review_GivenReviewedRequest_ShouldBeRefused(bool approvedBefore)
    {
        var request = Propose();
        if (approvedBefore)
        {
            Approve();
        }
        else
        {
            Reject();
        }

        var status = request.Status;

        FluentActions.Invoking(Approve).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(Reject).Should().Throw<InvalidOperationException>();
        request.Status.Should().Be(status);
        request.Log.Should().HaveCount(2);

        void Approve() => request.Approve(new WooRequestDetails("Eva Smit", ["de energierekeningen"], null, ReceivedOn), Employee, Now);
        void Reject() => request.Reject("Dubbel", Employee, Now);
    }

    [Test]
    [Arguments(2026, 9, 4)] // tomorrow
    [Arguments(2022, 4, 30)] // before the Woo
    public void Request_GivenImpossibleDayOfReceipt_ShouldBeRefused(int year, int month, int day)
    {
        var impossible = new DateOnly(year, month, day);
        var request = Propose();

        FluentActions.Invoking(() => WooRequest.WithoutProposal(Mail, impossible, Employee, Now)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => request.Approve(new WooRequestDetails("Eva", ["iets"], null, impossible), Employee, Now))
            .Should().Throw<ArgumentException>();
        request.Status.Should().Be(WooRequestStatus.ToReview);
        request.Log.Should().ContainSingle();
    }

    [Test]
    public void Reject_GivenNoReason_ShouldBeRefused() =>
        FluentActions.Invoking(() => Propose().Reject(" ", Employee, Now)).Should().Throw<ArgumentException>();

    [Test]
    [Arguments(" ", "de energierekeningen")]
    [Arguments("Eva Smit", " ")]
    public void Details_GivenIncompleteRequest_ShouldBeRefused(string applicant, string item) =>
        FluentActions.Invoking(() => new WooRequestDetails(applicant, [item], null, ReceivedOn))
            .Should().Throw<ArgumentException>().Which.Message.Should().NotContain("Eva");

    [Test]
    [Arguments("", "Jeroen")]
    [Arguments("id-1", "")]
    public void Employee_GivenNoIdentity_ShouldBeRefused(string id, string name) =>
        FluentActions.Invoking(() => new Employee(id, name)).Should().Throw<ArgumentException>();

    [Test]
    public void ToString_GivenPersonalData_ShouldNotShowIt()
    {
        var request = Propose();
        var details = new WooRequestDetails("Eva Smit", ["de energierekeningen"], null, ReceivedOn);

        $"{request} {request.Log[0]} {details} {Employee}".Should().NotContainAny("Eva", "energie", "Jeroen");
    }

    private static WooRequest Propose() => WooRequest.FromProposal(
        Mail, WooRequestProposal.Create(Mail, "Eva Smit", ["de energierekeningen"], "2024"), "fake-model", ReceivedOn, Employee, Now);

    private static IEnumerable<string> Describe(WooRequest request) => request.Log.Select(entry =>
        $"{entry.Number} {entry.Action}" + (entry.Field is null ? "" : $" {entry.Field}: {entry.OldValue} > {entry.NewValue}"));
}
