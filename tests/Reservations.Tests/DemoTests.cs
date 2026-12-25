using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Reservations.Tests;

public class DemoTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Demo_has_reservations_today_and_restarting_does_not_repeat_them()
    {
        for (var start = 0; start < 2; start++)
        {
            await using var demo = factory.WithWebHostBuilder(b => b.UseSetting("SeedDemoData", "true"));
            var client = demo.CreateClient();
            var response = await client.PostAsJsonAsync(
                "/api/auth/login", new { email = "staff@demo.example", password = "demo-password" });
            var login = await response.Content.ReadFromJsonAsync<JsonElement>();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());

            var today = await client.GetFromJsonAsync<List<JsonElement>>(
                $"/api/restaurants/{login.GetProperty("restaurantId")}/reservations?date={ApiFactory.Now:yyyy-MM-dd}");

            Assert.Equal(4, today!.Count);
        }
    }

    [Fact]
    public async Task Demo_account_is_only_announced_when_enabled()
    {
        var info = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/demo");

        Assert.False(info.GetProperty("enabled").GetBoolean());
    }
}
