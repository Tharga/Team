namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Where a calendar day in a time zone begins, in UTC. The views use it so that "today" and a picked day follow the
/// reader's clock rather than the server's.
/// </summary>
internal static class DisplayDay
{
    /// <summary>The start of <paramref name="day"/> in <paramref name="zone"/>, in UTC.</summary>
    /// <remarks>In a zone that moves its clocks forward at midnight, the start of that day does not exist; the day then starts when the clocks have moved.</remarks>
    public static DateTime StartUtc(DateTime day, TimeZoneInfo zone)
    {
        var start = DateTime.SpecifyKind(day.Date, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(start)) start = start.AddHours(1);

        return TimeZoneInfo.ConvertTimeToUtc(start, zone);
    }

    /// <summary>The start of the current day in <paramref name="zone"/>, in UTC.</summary>
    public static DateTime TodayStartUtc(DateTime utcNow, TimeZoneInfo zone)
        => StartUtc(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), zone), zone);
}
