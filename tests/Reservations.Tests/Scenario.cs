using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Reservations.Tests;

/// <summary>A restaurant with one table for four, and a signed-in client for each role.</summary>
public sealed class Scenario
{
    public required ApiFactory Factory { get; init; }
    public required HttpClient Admin { get; init; }
    public required HttpClient Staff { get; init; }
    public required HttpClient Customer { get; init; }
    public required int RestaurantId { get; init; }
    public required int TableId { get; init; }

    public static async Task<Scenario> CreateAsync(ApiFactory factory, string opensAt = "12:00", string closesAt = "23:00")
    {
        var admin = await SignInAsync(factory, ApiFactory.AdminEmail);
        var restaurantId = await IdOf(await admin.PostAsJsonAsync("/api/restaurants", new { name = "Tasca", opensAt, closesAt }));

        var staffEmail = NewEmail();
        await IdOf(await admin.PostAsJsonAsync(
            $"/api/restaurants/{restaurantId}/staff", new { email = staffEmail, password = ApiFactory.Password }));

        return new Scenario
        {
            Factory = factory,
            Admin = admin,
            Staff = await SignInAsync(factory, staffEmail),
            Customer = await RegisterAsync(factory),
            RestaurantId = restaurantId,
            TableId = await IdOf(await AddTableAsync(admin, restaurantId, number: 1, capacity: 4))
        };
    }

    public Task<HttpResponseMessage> ReserveAsync(string startsAt, int partySize = 2, HttpClient? client = null) =>
        (client ?? Customer).PostAsJsonAsync("/api/reservations", new { tableId = TableId, startsAt, partySize });

    public Task<HttpResponseMessage> AddTableAsync(int number, int capacity) =>
        AddTableAsync(Admin, RestaurantId, number, capacity);

    public static async Task<HttpClient> RegisterAsync(ApiFactory factory, string? email = null)
    {
        var client = factory.CreateClient();
        return await AuthenticateAsync(client, await client.PostAsJsonAsync(
            "/api/auth/register", new { name = "Ana", email = email ?? NewEmail(), password = ApiFactory.Password }));
    }

    public static async Task<HttpClient> SignInAsync(ApiFactory factory, string email)
    {
        var client = factory.CreateClient();
        return await AuthenticateAsync(client, await client.PostAsJsonAsync(
            "/api/auth/login", new { email, password = ApiFactory.Password }));
    }

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    public static async Task<int> IdOf(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static Task<HttpResponseMessage> AddTableAsync(HttpClient client, int restaurantId, int number, int capacity) =>
        client.PostAsJsonAsync($"/api/restaurants/{restaurantId}/tables", new { number, capacity });

    private static async Task<HttpClient> AuthenticateAsync(HttpClient client, HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());
        return client;
    }
}
