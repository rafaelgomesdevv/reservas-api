using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Reservations.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string EightPm = "2027-03-12T20:00:00Z";

    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Reservation_is_created_and_can_be_read_back()
    {
        var (_, tableId, customerId) = await SeedAsync();

        var response = await ReserveAsync(tableId, customerId, EightPm);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal(tableId, saved.GetProperty("tableId").GetInt32());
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
        var (_, tableId, customerId) = await SeedAsync();
        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(tableId, customerId, EightPm)).StatusCode);

        var second = await ReserveAsync(tableId, customerId, secondStart);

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
        var (_, tableId, customerId) = await SeedAsync();

        var response = await ReserveAsync(tableId, customerId, start, partySize);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains(reason, problem!.Detail);
    }

    [Fact]
    public async Task Cancelling_frees_the_table_and_can_be_repeated()
    {
        var (_, tableId, customerId) = await SeedAsync();
        var reservationId = await IdOf(await ReserveAsync(tableId, customerId, EightPm));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var cancelled = await client.PostAsync($"/api/reservations/{reservationId}/cancel", null);
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        }

        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(tableId, customerId, EightPm)).StatusCode);
    }

    [Fact]
    public async Task Availability_leaves_out_taken_and_small_tables()
    {
        var (restaurantId, tableId, customerId) = await SeedAsync();
        await AddTableAsync(restaurantId, number: 2, capacity: 2);
        var bigTable = await IdOf(await AddTableAsync(restaurantId, number: 3, capacity: 8));
        await ReserveAsync(tableId, customerId, EightPm);

        var free = await client.GetFromJsonAsync<List<JsonElement>>(
            $"/api/restaurants/{restaurantId}/availability?startsAt={EightPm}&partySize=4");

        Assert.Equal([bigTable], free!.Select(t => t.GetProperty("id").GetInt32()));
    }

    [Fact]
    public async Task Daily_list_uses_the_restaurants_calendar_day()
    {
        var (restaurantId, tableId, customerId) = await SeedAsync(opensAt: "19:00", closesAt: "03:00");
        // 00:30 on 2 July in Lisbon is still 1 July in UTC.
        var reservationId = await IdOf(await ReserveAsync(tableId, customerId, "2027-07-01T23:30:00Z"));

        Assert.Empty(await ListDayAsync("2027-07-01"));
        Assert.Equal([reservationId], await ListDayAsync("2027-07-02"));

        async Task<IEnumerable<int>> ListDayAsync(string date) =>
            (await client.GetFromJsonAsync<List<JsonElement>>($"/api/restaurants/{restaurantId}/reservations?date={date}"))!
                .Select(r => r.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Duplicates_are_rejected()
    {
        var (restaurantId, _, _) = await SeedAsync();
        var email = $"{Guid.NewGuid():N}@example.com";
        await CreateCustomerAsync(email);

        Assert.Equal(HttpStatusCode.Conflict, (await AddTableAsync(restaurantId, number: 1, capacity: 2)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CreateCustomerAsync(email.ToUpperInvariant())).StatusCode);
    }

    [Fact]
    public async Task Restaurant_can_be_updated()
    {
        var (restaurantId, _, _) = await SeedAsync();

        var response = await client.PutAsJsonAsync($"/api/restaurants/{restaurantId}",
            new { name = "New name", opensAt = "18:00", closesAt = "22:00", reservationMinutes = 60 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await client.GetFromJsonAsync<JsonElement>($"/api/restaurants/{restaurantId}");
        Assert.Equal("New name", saved.GetProperty("name").GetString());
        Assert.Equal(60, saved.GetProperty("reservationMinutes").GetInt32());
    }

    [Theory]
    [InlineData("/api/restaurants", """{"name":"X","opensAt":"12:00"}""")]
    [InlineData("/api/restaurants", """{"name":"  ","opensAt":"12:00","closesAt":"23:00"}""")]
    [InlineData("/api/restaurants", """{"name":"X","opensAt":"12:00","closesAt":"23:00","timeZoneId":"Mars/Base"}""")]
    [InlineData("/api/customers", """{"name":"Ana","email":"not-an-email"}""")]
    [InlineData("/api/reservations", """{"tableId":1,"customerId":1,"partySize":2}""")]
    public async Task Invalid_input_is_a_400(string url, string json)
    {
        var response = await client.PostAsync(url, new StringContent(json, null, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_ids_are_a_404()
    {
        var (_, tableId, customerId) = await SeedAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/restaurants/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/restaurants/999999/tables")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/customers/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/reservations/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReserveAsync(999999, customerId, EightPm)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReserveAsync(tableId, 999999, EightPm)).StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_is_served()
    {
        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        Assert.True(document.GetProperty("paths").TryGetProperty("/api/reservations", out _));
    }

    private async Task<(int RestaurantId, int TableId, int CustomerId)> SeedAsync(
        string opensAt = "12:00", string closesAt = "23:00")
    {
        var restaurantId = await IdOf(await client.PostAsJsonAsync(
            "/api/restaurants", new { name = "Tasca", opensAt, closesAt }));
        var tableId = await IdOf(await AddTableAsync(restaurantId, number: 1, capacity: 4));
        var customerId = await IdOf(await CreateCustomerAsync($"{Guid.NewGuid():N}@example.com"));
        return (restaurantId, tableId, customerId);
    }

    private Task<HttpResponseMessage> AddTableAsync(int restaurantId, int number, int capacity) =>
        client.PostAsJsonAsync($"/api/restaurants/{restaurantId}/tables", new { number, capacity });

    private Task<HttpResponseMessage> CreateCustomerAsync(string email) =>
        client.PostAsJsonAsync("/api/customers", new { name = "Ana", email });

    private Task<HttpResponseMessage> ReserveAsync(int tableId, int customerId, string startsAt, int partySize = 2) =>
        client.PostAsJsonAsync("/api/reservations", new { tableId, customerId, startsAt, partySize });

    private static async Task<int> IdOf(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
