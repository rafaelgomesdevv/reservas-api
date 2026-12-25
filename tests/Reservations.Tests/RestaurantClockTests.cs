using Reservations.Api.Domain;

namespace Reservations.Tests;

public class RestaurantClockTests
{
    [Theory]
    [InlineData("19:00", "20:30", true)]   // starts at opening time
    [InlineData("21:30", "23:00", true)]   // ends at closing time
    [InlineData("18:59", "20:29", false)]
    [InlineData("21:31", "23:01", false)]
    public void Same_day_shift(string start, string end, bool expected)
    {
        var restaurant = Create("19:00", "23:00");

        Assert.Equal(expected, RestaurantClock.IsOpenDuring(restaurant, Winter(12, start), Winter(12, end)));
    }

    [Theory]
    [InlineData(12, "23:30", 13, "01:00", true)]   // crosses midnight
    [InlineData(13, "00:30", 13, "02:00", true)]   // belongs to the shift that opened the day before
    [InlineData(13, "00:31", 13, "02:01", false)]
    [InlineData(13, "12:00", 13, "13:30", false)]
    public void Shift_that_closes_after_midnight(int startDay, string start, int endDay, string end, bool expected)
    {
        var restaurant = Create("19:00", "02:00");

        Assert.Equal(expected, RestaurantClock.IsOpenDuring(restaurant, Winter(startDay, start), Winter(endDay, end)));
    }

    [Fact]
    public void Opening_hours_follow_summer_time()
    {
        var restaurant = Create("19:00", "23:00");
        var sevenPmInLisbon = new DateTimeOffset(2027, 7, 1, 18, 0, 0, TimeSpan.Zero);

        Assert.True(RestaurantClock.IsOpenDuring(restaurant, sevenPmInLisbon, sevenPmInLisbon.AddMinutes(90)));
        Assert.False(RestaurantClock.IsOpenDuring(restaurant, sevenPmInLisbon.AddHours(-1), sevenPmInLisbon));
    }

    [Theory]
    [InlineData("Europe/Lisbon", "2027-03-28", 23)]
    [InlineData("Europe/Lisbon", "2027-10-31", 25)]
    [InlineData("Europe/Lisbon", "2027-07-01", 24)]
    [InlineData("Atlantic/Azores", "2027-03-28", 23)]   // midnight does not exist
    [InlineData("Atlantic/Azores", "2027-10-31", 25)]   // midnight happens twice
    public void Days_have_the_right_length_when_clocks_change(string timeZoneId, string day, int expectedHours)
    {
        var (from, to) = RestaurantClock.DayInUtc(DateOnly.Parse(day), timeZoneId);

        Assert.Equal(TimeSpan.FromHours(expectedHours), to - from);
    }

    private static DateTimeOffset Winter(int day, string time) =>
        new(new DateOnly(2027, 1, day).ToDateTime(TimeOnly.Parse(time)), TimeSpan.Zero);

    private static Restaurant Create(string opensAt, string closesAt) => new()
    {
        Name = "Test",
        TimeZoneId = "Europe/Lisbon",
        OpensAt = TimeOnly.Parse(opensAt),
        ClosesAt = TimeOnly.Parse(closesAt),
        ReservationMinutes = 90
    };
}
