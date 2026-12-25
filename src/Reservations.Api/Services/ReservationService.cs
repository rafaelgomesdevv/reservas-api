using Microsoft.EntityFrameworkCore;
using Reservations.Api.Contracts;
using Reservations.Api.Data;
using Reservations.Api.Domain;
using Reservations.Api.Infrastructure;

namespace Reservations.Api.Services;

public class ReservationService(AppDbContext db, TimeProvider clock)
{
    private const int MaxDaysAhead = 365;

    public async Task<ReservationResponse> GetAsync(int id, CancellationToken ct) =>
        ReservationResponse.From(await FindAsync(id, ct));

    public async Task<ReservationResponse> CreateAsync(ReservationRequest request, CancellationToken ct)
    {
        var table = await db.Tables.Include(t => t.Restaurant).SingleOrDefaultAsync(t => t.Id == request.TableId, ct)
            ?? throw ApiException.NotFound("Table", request.TableId);

        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, ct))
        {
            throw ApiException.NotFound("Customer", request.CustomerId);
        }

        if (request.PartySize > table.Capacity)
        {
            throw ApiException.RuleBroken($"Table {table.Number} seats {table.Capacity}, not {request.PartySize}.");
        }

        var (startsAt, endsAt) = GetValidPeriod(table.Restaurant, request.StartsAt);

        // Known gap: two simultaneous requests can both pass this check before either is saved.
        // Closing it needs the database's help; see "Limitações conhecidas" in the README.
        if (await Overlapping(startsAt, endsAt).AnyAsync(r => r.TableId == table.Id, ct))
        {
            throw ApiException.Conflict($"Table {table.Number} is already reserved for that time.");
        }

        var reservation = new Reservation
        {
            TableId = table.Id,
            CustomerId = request.CustomerId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            PartySize = request.PartySize,
            Status = ReservationStatus.Confirmed
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync(ct);
        return ReservationResponse.From(reservation);
    }

    /// <summary>Cancelling twice is harmless: the second call returns the same result.</summary>
    public async Task<ReservationResponse> CancelAsync(int id, CancellationToken ct)
    {
        var reservation = await FindAsync(id, ct);
        if (reservation.Status != ReservationStatus.Cancelled)
        {
            if (reservation.StartsAt <= clock.GetUtcNow())
            {
                throw ApiException.RuleBroken("A reservation that has already started cannot be cancelled.");
            }

            reservation.Status = ReservationStatus.Cancelled;
            await db.SaveChangesAsync(ct);
        }

        return ReservationResponse.From(reservation);
    }

    public async Task<List<ReservationResponse>> ListForDayAsync(int restaurantId, DateOnly day, CancellationToken ct)
    {
        if (day.Year is < 2000 or > 2100)
        {
            throw ApiException.RuleBroken("The date must be between the years 2000 and 2100.");
        }

        var restaurant = await FindRestaurantAsync(restaurantId, ct);
        var (from, to) = RestaurantClock.DayInUtc(day, restaurant.TimeZoneId);
        var reservations = await db.Reservations.AsNoTracking()
            .Where(r => r.Table.RestaurantId == restaurantId && r.StartsAt >= from && r.StartsAt < to)
            .OrderBy(r => r.StartsAt).ThenBy(r => r.Id)
            .ToListAsync(ct);
        return reservations.ConvertAll(ReservationResponse.From);
    }

    /// <summary>Free tables that fit the party, smallest first.</summary>
    public async Task<List<TableResponse>> FindFreeTablesAsync(
        int restaurantId, DateTimeOffset requestedStart, int partySize, CancellationToken ct)
    {
        var restaurant = await FindRestaurantAsync(restaurantId, ct);
        var (startsAt, endsAt) = GetValidPeriod(restaurant, requestedStart);
        var taken = Overlapping(startsAt, endsAt);

        var tables = await db.Tables.AsNoTracking()
            .Where(t => t.RestaurantId == restaurantId && t.Capacity >= partySize)
            .Where(t => !taken.Any(r => r.TableId == t.Id))
            .OrderBy(t => t.Capacity).ThenBy(t => t.Number)
            .ToListAsync(ct);
        return tables.ConvertAll(TableResponse.From);
    }

    private (DateTimeOffset StartsAt, DateTimeOffset EndsAt) GetValidPeriod(Restaurant restaurant, DateTimeOffset requestedStart)
    {
        var now = clock.GetUtcNow();
        var startsAt = requestedStart.ToUniversalTime();

        if (startsAt <= now)
        {
            throw ApiException.RuleBroken("Reservations must start in the future.");
        }

        if (startsAt > now.AddDays(MaxDaysAhead))
        {
            throw ApiException.RuleBroken($"Reservations can be made at most {MaxDaysAhead} days ahead.");
        }

        var endsAt = startsAt.AddMinutes(restaurant.ReservationMinutes);
        if (!RestaurantClock.IsOpenDuring(restaurant, startsAt, endsAt))
        {
            throw ApiException.RuleBroken(
                $"The restaurant is open from {restaurant.OpensAt:HH\\:mm} to {restaurant.ClosesAt:HH\\:mm} " +
                $"and holds tables for {restaurant.ReservationMinutes} minutes.");
        }

        return (startsAt, endsAt);
    }

    private IQueryable<Reservation> Overlapping(DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        db.Reservations.Where(r =>
            r.Status == ReservationStatus.Confirmed && r.StartsAt < endsAt && r.EndsAt > startsAt);

    private async Task<Reservation> FindAsync(int id, CancellationToken ct) =>
        await db.Reservations.FindAsync([id], ct) ?? throw ApiException.NotFound("Reservation", id);

    private async Task<Restaurant> FindRestaurantAsync(int id, CancellationToken ct) =>
        await db.Restaurants.FindAsync([id], ct) ?? throw ApiException.NotFound("Restaurant", id);
}
