namespace Reservations.Api.Domain;

/// <summary>Translates between UTC instants and the wall clock of a restaurant.</summary>
public static class RestaurantClock
{
    public static bool IsOpenDuring(Restaurant restaurant, DateTimeOffset startsAt, DateTimeOffset endsAt)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
        var localStart = TimeZoneInfo.ConvertTime(startsAt, zone).DateTime;
        var localEnd = TimeZoneInfo.ConvertTime(endsAt, zone).DateTime;
        var startDay = DateOnly.FromDateTime(localStart);

        // A 00:30 booking may belong to the shift that opened the evening before.
        return FitsShiftOpeningOn(startDay) || FitsShiftOpeningOn(startDay.AddDays(-1));

        bool FitsShiftOpeningOn(DateOnly day)
        {
            var opens = day.ToDateTime(restaurant.OpensAt);
            var closes = day.ToDateTime(restaurant.ClosesAt);
            if (closes <= opens)
            {
                closes = closes.AddDays(1);
            }

            return localStart >= opens && localEnd <= closes;
        }
    }

    /// <summary>The UTC range [From, To) covering a calendar day in the given time zone.</summary>
    public static (DateTimeOffset From, DateTimeOffset To) DayInUtc(DateOnly day, string timeZoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return (StartOfDay(day, zone), StartOfDay(day.AddDays(1), zone));
    }

    private static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);

        // In the Azores the clocks change at midnight, so 00:00 is skipped in spring
        // and happens twice in autumn.
        while (zone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddMinutes(15);
        }

        var offset = zone.IsAmbiguousTime(midnight)
            ? zone.GetAmbiguousTimeOffsets(midnight).Max()
            : zone.GetUtcOffset(midnight);

        return new DateTimeOffset(midnight, offset).ToUniversalTime();
    }
}
