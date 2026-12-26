using System.Globalization;
using AwesomeAssertions;
using DutchGovRag.Domain.Calendar;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.UnitTests.WooRequests;

public class DecisionDeadlineTests
{
    [Test]
    [Arguments("2026-09-01", "2026-09-29")] // four weeks
    [Arguments("2026-09-05", "2026-10-05")] // Saturday, so Monday
    [Arguments("2026-11-27", "2026-12-28")] // Christmas Day and a weekend after it
    [Arguments("2025-12-04", "2026-01-02")] // New Year's Day
    [Arguments("2026-03-06", "2026-04-07")] // Good Friday, the weekend and Easter Monday
    [Arguments("2026-03-30", "2026-04-28")] // King's Day
    [Arguments("2026-04-07", "2026-05-06")] // 5 May
    [Arguments("2026-04-16", "2026-05-15")] // Ascension Day
    [Arguments("2026-04-27", "2026-05-26")] // Whit Monday
    public void Deadline_GivenDayOfReceipt_ShouldBeAWorkingDayAfterFourWeeks(string receivedOn, string expected) =>
        DecisionDeadline.ForRequestReceivedOn(Day(receivedOn)).Date.Should().Be(Day(expected));

    /// <summary>The list of requests is sorted by the day of receipt and says that it is sorted by deadline.</summary>
    [Test]
    public void Deadline_GivenLaterReceipt_ShouldNeverBeEarlier()
    {
        var deadlines = Enumerable.Range(0, 5 * 365)
            .Select(days => DecisionDeadline.ForRequestReceivedOn(new DateOnly(2024, 1, 1).AddDays(days)).Date);

        deadlines.Should().BeInAscendingOrder();
    }

    [Test]
    public void HasPassed_GivenTheDeadlineItself_ShouldStillBeInTime()
    {
        var deadline = DecisionDeadline.ForRequestReceivedOn(Day("2026-09-01"));

        deadline.HasPassedOn(Day("2026-09-29")).Should().BeFalse();
        deadline.HasPassedOn(Day("2026-09-30")).Should().BeTrue();
    }

    [Test]
    [Arguments("2024-04-01")] // Easter Monday
    [Arguments("2025-04-21")]
    [Arguments("2027-03-29")]
    [Arguments("2038-04-26")] // the latest that Easter can be
    [Arguments("2025-04-26")] // King's Day, because the 27th is a Sunday
    public void IsHoliday_GivenMovingHoliday_ShouldKnowIt(string day) => DutchCalendar.IsHoliday(Day(day)).Should().BeTrue();

    [Test]
    [Arguments("2025-04-27")]
    [Arguments("2026-12-24")]
    [Arguments("2026-12-31")]
    public void IsHoliday_GivenOrdinaryDay_ShouldNotBeOne(string day) => DutchCalendar.IsHoliday(Day(day)).Should().BeFalse();

    [Test]
    [Arguments("2026-07-01T21:59:00Z", "2026-07-01")]
    [Arguments("2026-07-01T22:00:00Z", "2026-07-02")] // summer time
    [Arguments("2026-12-01T22:30:00Z", "2026-12-01")]
    [Arguments("2026-12-01T23:00:00Z", "2026-12-02")]
    public void DateOf_GivenLateEvening_ShouldBeTheDateInTheNetherlands(string moment, string expected) =>
        DutchCalendar.DateOf(DateTimeOffset.Parse(moment, CultureInfo.InvariantCulture)).Should().Be(Day(expected));

    private static DateOnly Day(string text) => DateOnly.ParseExact(text, "O", CultureInfo.InvariantCulture);
}
