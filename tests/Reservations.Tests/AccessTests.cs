using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Reservations.Tests;

public class AccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string EightPm = "2027-03-12T20:00:00Z";

    [Theory]
    [InlineData("GET", "/api/reservations/1")]
    [InlineData("GET", "/api/reservations/mine")]
    [InlineData("POST", "/api/reservations/1/cancel")]
    [InlineData("GET", "/api/restaurants/1/reservations?date=2027-03-12")]
    [InlineData("GET", "/api/customers/1")]
    [InlineData("GET", "/api/customers?email=ana@example.com")]
    public async Task Private_endpoints_need_a_login(string method, string url)
    {
        var response = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Restaurants_and_tables_are_public()
    {
        var scenario = await Scenario.CreateAsync(factory);
        var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/api/restaurants")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"/api/restaurants/{scenario.RestaurantId}/tables")).StatusCode);
    }

    [Fact]
    public async Task Only_administrators_set_up_restaurants()
    {
        var scenario = await Scenario.CreateAsync(factory);
        var restaurant = new { name = "Mine now", opensAt = "12:00", closesAt = "23:00" };
        var staff = new { email = Scenario.NewEmail(), password = ApiFactory.Password };

        foreach (var client in new[] { scenario.Staff, scenario.Customer })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/restaurants", restaurant)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PutAsJsonAsync($"/api/restaurants/{scenario.RestaurantId}", restaurant)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PostAsJsonAsync($"/api/restaurants/{scenario.RestaurantId}/staff", staff)).StatusCode);
        }
    }

    [Fact]
    public async Task Reservations_of_other_people_look_like_they_do_not_exist()
    {
        var mine = await Scenario.CreateAsync(factory);
        var other = await Scenario.CreateAsync(factory);
        var reservationId = await Scenario.IdOf(await mine.ReserveAsync(EightPm));

        foreach (var stranger in new[] { other.Customer, other.Staff })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/reservations/{reservationId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await stranger.PostAsync($"/api/reservations/{reservationId}/cancel", null)).StatusCode);
        }

        foreach (var allowed in new[] { mine.Customer, mine.Staff, mine.Admin })
        {
            Assert.Equal(HttpStatusCode.OK, (await allowed.GetAsync($"/api/reservations/{reservationId}")).StatusCode);
        }
    }

    [Fact]
    public async Task Staff_only_work_with_their_own_restaurant()
    {
        var mine = await Scenario.CreateAsync(factory);
        var other = await Scenario.CreateAsync(factory);
        var customerId = await Scenario.IdOf(await mine.Staff.PostAsJsonAsync(
            "/api/customers", new { name = "Rui", email = Scenario.NewEmail() }));

        var ownTable = await mine.Staff.PostAsJsonAsync("/api/reservations",
            new { tableId = mine.TableId, customerId, startsAt = EightPm, partySize = 2 });
        var otherTable = await mine.Staff.PostAsJsonAsync("/api/reservations",
            new { tableId = other.TableId, customerId, startsAt = EightPm, partySize = 2 });
        var otherList = await mine.Staff.GetAsync($"/api/restaurants/{other.RestaurantId}/reservations?date=2027-03-12");

        Assert.Equal(HttpStatusCode.Created, ownTable.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherTable.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mine.Staff.GetAsync($"/api/customers/{customerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Staff.GetAsync($"/api/customers/{customerId}")).StatusCode);
    }

    [Fact]
    public async Task Customers_cannot_book_in_someone_elses_name()
    {
        var scenario = await Scenario.CreateAsync(factory);
        var someoneElse = await Scenario.IdOf(await scenario.Staff.PostAsJsonAsync(
            "/api/customers", new { name = "Rui", email = Scenario.NewEmail() }));

        var response = await scenario.Customer.PostAsJsonAsync("/api/reservations",
            new { tableId = scenario.TableId, customerId = someoneElse, startsAt = EightPm, partySize = 2 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = "wrong" });
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await DetailOf(wrongPassword), await DetailOf(unknownEmail));

        static async Task<string?> DetailOf(HttpResponseMessage response) =>
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
    }

    [Fact]
    public async Task Tampered_token_is_rejected()
    {
        var client = await Scenario.RegisterAsync(factory);
        var parts = client.DefaultRequestHeaders.Authorization!.Parameter!.Split('.');
        var payload = System.Text.Encoding.UTF8.GetString(Microsoft.IdentityModel.Tokens.Base64UrlEncoder.DecodeBytes(parts[1]));
        parts[1] = Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode(payload.Replace("\"Customer\"", "\"Admin\""));
        client.DefaultRequestHeaders.Authorization = new("Bearer", string.Join('.', parts));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/reservations/mine")).StatusCode);
    }

    [Fact]
    public async Task Repeated_login_attempts_are_blocked()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("LoginAttemptsPerMinute", "3"));
        var client = limited.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "wrong" });
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(Enumerable.Repeat(HttpStatusCode.Unauthorized, 3).Append(HttpStatusCode.TooManyRequests), statuses);
    }

    [Fact]
    public async Task Login_attempts_are_counted_per_visitor_behind_a_proxy()
    {
        await using var limited = factory.WithWebHostBuilder(b => b
            .UseSetting("LoginAttemptsPerMinute", "1")
            .UseSetting("ClientAddressHeader", "CF-Connecting-IP"));
        var client = limited.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await AttemptFrom("198.51.100.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await AttemptFrom("198.51.100.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await AttemptFrom("198.51.100.2"));

        async Task<HttpStatusCode> AttemptFrom(string address)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = "nobody@example.com", password = "wrong" })
            };
            request.Headers.Add("CF-Connecting-IP", address);
            return (await client.SendAsync(request)).StatusCode;
        }
    }
}
