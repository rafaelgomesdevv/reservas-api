using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Reservations.Tests;

public class ReservationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string EightPm = "2027-03-12T20:00:00Z";

    [Fact]
    public async Task Reservation_is_created_and_can_be_read_back()
    {
        var scenario = await Scenario.CreateAsync(factory);

        var response = await scenario.ReserveAsync(EightPm);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await scenario.Customer.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal(scenario.TableId, saved.GetProperty("tableId").GetInt32());
        Assert.Equal("Ana", saved.GetProperty("customerName").GetString());
        Assert.Equal("Confirmed", saved.GetProperty("status").GetString());
        Assert.Equal(DateTimeOffset.Parse("2027-03-12T21:30:00Z"), saved.GetProperty("endsAt").GetDateTimeOffset());
    }

    [Theory]
    [InlineData("2027-03-12T20:00:00Z", HttpStatusCode.Conflict)]
    [InlineData("2027-03-12T21:00:00+01:00", HttpStatusCode.Conflict)]   // same instant, other offset
    [InlineData("2027-03-12T21:29:00Z", HttpStatusCode.Conflict)]
    [InlineData("2027-03-12T18:31:00Z", HttpStatusCode.Conflict)]
    [InlineData("2027-03-12T21:30:00Z", HttpStatusCode.Created)]         // back to back
    [InlineData("2027-03-12T18:30:00Z", HttpStatusCode.Created)]
    public async Task Table_cannot_be_reserved_twice_at_the_same_time(string secondStart, HttpStatusCode expected)
    {
        var scenario = await Scenario.CreateAsync(factory);
        Assert.Equal(HttpStatusCode.Created, (await scenario.ReserveAsync(EightPm)).StatusCode);

        var second = await scenario.ReserveAsync(secondStart);

        Assert.Equal(expected, second.StatusCode);
    }

    [Theory]
    [InlineData("2027-03-01T12:00:00Z", 2, "future")]
    [InlineData("2028-03-12T20:00:00Z", 2, "365 days")]
    [InlineData("9999-12-31T23:59:59Z", 2, "365 days")]
    [InlineData("2027-03-12T10:00:00Z", 2, "open from 12:00 to 23:00")]
    [InlineData("2027-03-12T22:00:00Z", 2, "open from 12:00 to 23:00")]
    [InlineData(EightPm, 5, "seats 4")]
    public async Task Reservation_that_breaks_a_rule_is_rejected_with_the_reason(string start, int partySize, string reason)
    {
        var scenario = await Scenario.CreateAsync(factory);

        var response = await scenario.ReserveAsync(start, partySize);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains(reason, problem!.Detail);
    }

    [Fact]
    public async Task Cancelling_frees_the_table_and_can_be_repeated()
    {
        var scenario = await Scenario.CreateAsync(factory);
        var reservationId = await Scenario.IdOf(await scenario.ReserveAsync(EightPm));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var cancelled = await scenario.Customer.PostAsync($"/api/reservations/{reservationId}/cancel", null);
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        }

        Assert.Equal(HttpStatusCode.Created, (await scenario.ReserveAsync(EightPm)).StatusCode);
    }

    [Fact]
    public async Task Availability_leaves_out_taken_and_small_tables()
    {
        var scenario = await Scenario.CreateAsync(factory);
        await scenario.AddTableAsync(number: 2, capacity: 2);
        var bigTable = await Scenario.IdOf(await scenario.AddTableAsync(number: 3, capacity: 8));
        await scenario.ReserveAsync(EightPm);

        var free = await factory.CreateClient().GetFromJsonAsync<List<JsonElement>>(
            $"/api/restaurants/{scenario.RestaurantId}/availability?startsAt={EightPm}&partySize=4");

        Assert.Equal([bigTable], free!.Select(t => t.GetProperty("id").GetInt32()));
    }

    [Fact]
    public async Task Daily_list_uses_the_restaurants_calendar_day()
    {
        var scenario = await Scenario.CreateAsync(factory, opensAt: "19:00", closesAt: "03:00");
        // 00:30 on 2 July in Lisbon is still 1 July in UTC.
        var reservationId = await Scenario.IdOf(await scenario.ReserveAsync("2027-07-01T23:30:00Z"));

        Assert.Empty(await ListDayAsync("2027-07-01"));
        Assert.Equal([reservationId], await ListDayAsync("2027-07-02"));

        async Task<IEnumerable<int>> ListDayAsync(string date) =>
            (await scenario.Staff.GetFromJsonAsync<List<JsonElement>>(
                $"/api/restaurants/{scenario.RestaurantId}/reservations?date={date}"))!
                .Select(r => r.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Customers_page_through_their_own_reservations()
    {
        var scenario = await Scenario.CreateAsync(factory);
        var first = await Scenario.IdOf(await scenario.ReserveAsync("2027-03-12T20:00:00Z"));
        await scenario.ReserveAsync("2027-03-13T20:00:00Z");
        await scenario.ReserveAsync("2027-03-14T20:00:00Z");
        await scenario.ReserveAsync("2027-03-15T20:00:00Z", client: await Scenario.RegisterAsync(factory));

        var page = await scenario.Customer.GetFromJsonAsync<JsonElement>("/api/reservations/mine?page=2&pageSize=2");

        Assert.Equal(3, page.GetProperty("total").GetInt32());
        Assert.Equal([first], page.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("id").GetInt32()));
    }
}
