using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Reservations.Tests;

/// <summary>Restaurants, tables, customers, input validation and API documentation.</summary>
public class SetupTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Duplicates_are_rejected()
    {
        var scenario = await Scenario.CreateAsync(factory);
        var email = Scenario.NewEmail();
        await Scenario.RegisterAsync(factory, email);

        var table = await scenario.AddTableAsync(number: 1, capacity: 2);
        var customer = await scenario.Staff.PostAsJsonAsync("/api/customers", new { name = "Ana", email = email.ToUpperInvariant() });
        var account = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/register", new { name = "Ana", email, password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.Conflict, table.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, customer.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, account.StatusCode);
    }

    [Fact]
    public async Task Restaurant_can_be_updated()
    {
        var scenario = await Scenario.CreateAsync(factory);

        var response = await scenario.Admin.PutAsJsonAsync($"/api/restaurants/{scenario.RestaurantId}",
            new { name = "New name", opensAt = "18:00", closesAt = "22:00", reservationMinutes = 60 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await scenario.Admin.GetFromJsonAsync<JsonElement>($"/api/restaurants/{scenario.RestaurantId}");
        Assert.Equal("New name", saved.GetProperty("name").GetString());
        Assert.Equal(60, saved.GetProperty("reservationMinutes").GetInt32());
    }

    [Theory]
    [InlineData("/api/restaurants", """{"name":"X","opensAt":"12:00"}""")]
    [InlineData("/api/restaurants", """{"name":"  ","opensAt":"12:00","closesAt":"23:00"}""")]
    [InlineData("/api/restaurants", """{"name":"X","opensAt":"12:00","closesAt":"23:00","timeZoneId":"Mars/Base"}""")]
    [InlineData("/api/customers", """{"name":"Ana","email":"not-an-email"}""")]
    [InlineData("/api/reservations", """{"tableId":1,"partySize":2}""")]
    [InlineData("/api/auth/register", """{"name":"Ana","email":"ana@example.com","password":"short"}""")]
    public async Task Invalid_input_is_a_400(string url, string json)
    {
        var admin = await Scenario.SignInAsync(factory, ApiFactory.AdminEmail);

        var response = await admin.PostAsync(url, new StringContent(json, null, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/restaurants?page=0")]
    [InlineData("/api/restaurants?pageSize=101")]
    [InlineData("/api/restaurants/1/reservations")]
    [InlineData("/api/restaurants/1/availability?startsAt=tomorrow&partySize=2")]
    public async Task Invalid_query_is_a_400(string url)
    {
        var admin = await Scenario.SignInAsync(factory, ApiFactory.AdminEmail);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("/api/restaurants/999999")]
    [InlineData("/api/restaurants/999999/tables")]
    [InlineData("/api/restaurants/999999/reservations?date=2027-03-12")]
    [InlineData("/api/customers/999999")]
    [InlineData("/api/reservations/999999")]
    public async Task Unknown_ids_are_a_404(string url)
    {
        var admin = await Scenario.SignInAsync(factory, ApiFactory.AdminEmail);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_describes_the_login()
    {
        var document = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        Assert.True(document.GetProperty("paths").TryGetProperty("/api/reservations", out _));
        Assert.True(document.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _));
    }
}
