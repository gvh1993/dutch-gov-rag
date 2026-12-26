namespace DutchGovRag.Domain.Calendar;

/// <summary>Days as Dutch law counts them (Algemene termijnenwet).</summary>
public static class DutchCalendar
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    /// <summary>The date in the Netherlands, which is a day ahead of UTC late in the evening.</summary>
    public static DateOnly DateOf(DateTimeOffset moment) => DateOnly.FromDateTime(ToLocalTime(moment).DateTime);

    public static DateTimeOffset ToLocalTime(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, Zone);

    /// <summary>The day itself, or the first one after it that is not a Saturday, Sunday or holiday (article 1).</summary>
    public static DateOnly ThisOrNextWorkingDay(DateOnly day)
    {
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || IsHoliday(day))
        {
            day = day.AddDays(1);
        }

        return day;
    }

    /// <summary>
    /// The holidays of article 3, with Good Friday. Without the extra days that the government can add by royal decree.
    /// </summary>
    public static bool IsHoliday(DateOnly day)
    {
        var easter = EasterSunday(day.Year);

        return (day.Month, day.Day) is (1, 1) or (5, 5) or (12, 25) or (12, 26)
            || day == KingsDay(day.Year)
            || day == easter.AddDays(-2) // Good Friday
            || day == easter.AddDays(1) // Easter Monday
            || day == easter.AddDays(39) // Ascension Day
            || day == easter.AddDays(50); // Whit Monday
    }

    /// <summary>27 April, or the day before when that is a Sunday.</summary>
    private static DateOnly KingsDay(int year)
    {
        var birthday = new DateOnly(year, 4, 27);

        return birthday.DayOfWeek == DayOfWeek.Sunday ? birthday.AddDays(-1) : birthday;
    }

    /// <summary>The method of Meeus, Jones and Butcher for the Gregorian calendar.</summary>
    private static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var (b, c) = Math.DivRem(year, 100);
        var (d, e) = Math.DivRem(b, 4);
        var g = ((8 * b) + 13) / 25;
        var h = ((19 * a) + b - d - g + 15) % 30;
        var (i, k) = Math.DivRem(c, 4);
        var l = (32 + (2 * e) + (2 * i) - h - k) % 7;
        var m = (a + (11 * h) + (22 * l)) / 451;
        var (month, day) = Math.DivRem(h + l - (7 * m) + 114, 31);

        return new DateOnly(year, month, day + 1);
    }
}
