using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Reservations.Api.Data;
using Reservations.Api.Domain;

namespace Reservations.Tests;

public class ConcurrencyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset EightPm = new(2027, 3, 12, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Only_one_of_many_simultaneous_requests_gets_the_table()
    {
        var scenario = await Scenario.CreateAsync(factory);

        var responses = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => scenario.ReserveAsync(EightPm.ToString("O"))));

        var byStatus = responses.CountBy(r => r.StatusCode).ToDictionary();
        Assert.Equal(new Dictionary<HttpStatusCode, int> { [HttpStatusCode.Created] = 1, [HttpStatusCode.Conflict] = 29 }, byStatus);
    }

    [Fact]
    public async Task Database_refuses_overlaps_even_without_the_service()
    {
        var scenario = await Scenario.CreateAsync(factory);
        await scenario.ReserveAsync(EightPm.ToString("O"));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Reservations.Add(new Reservation
        {
            TableId = scenario.TableId,
            CustomerId = await db.Reservations.Where(r => r.TableId == scenario.TableId).Select(r => r.CustomerId).SingleAsync(),
            StartsAt = EightPm.AddMinutes(30),
            EndsAt = EightPm.AddMinutes(120),
            PartySize = 2
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal(PostgresErrorCodes.ExclusionViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }
}
