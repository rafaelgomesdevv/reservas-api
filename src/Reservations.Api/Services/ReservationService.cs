using Microsoft.EntityFrameworkCore;
using Reservations.Api.Auth;
using Reservations.Api.Contracts;
using Reservations.Api.Data;
using Reservations.Api.Domain;
using Reservations.Api.Emails;
using Reservations.Api.Infrastructure;

namespace Reservations.Api.Services;

public class ReservationService(AppDbContext db, TimeProvider clock, CurrentUser currentUser)
{
    private const int MaxDaysAhead = 365;

    public async Task<ReservationResponse> GetAsync(int id, CancellationToken ct) =>
        await Visible().Where(r => r.Id == id).Select(ReservationResponse.Projection).SingleOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Reservation", id);

    /// <summary>The caller's own reservations, latest first.</summary>
    public async Task<PagedResponse<ReservationResponse>> ListMineAsync(PageRequest paging, CancellationToken ct) =>
        await db.Reservations.Where(r => r.CustomerId == currentUser.CustomerId)
            .OrderByDescending(r => r.StartsAt).ThenByDescending(r => r.Id)
            .Select(ReservationResponse.Projection)
            .ToPageAsync(paging, ct);

    public async Task<ReservationResponse> CreateAsync(ReservationRequest request, CancellationToken ct)
    {
        var table = await db.Tables.Include(t => t.Restaurant).SingleOrDefaultAsync(t => t.Id == request.TableId, ct)
            ?? throw ApiException.NotFound("Table", request.TableId);

        var customer = await ResolveCustomerAsync(request, table.RestaurantId, ct);

        if (request.PartySize > table.Capacity)
        {
            throw ApiException.RuleBroken($"Table {table.Number} seats {table.Capacity}, not {request.PartySize}.");
        }

        var (startsAt, endsAt) = GetValidPeriod(table.Restaurant, request.StartsAt);

        // Requests for the same table wait here for each other, so the check below sees every earlier
        // reservation. The database constraint remains the guarantee for code that skips this lock;
        // on its own it would work too, but simultaneous inserts could deadlock.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Tables" WHERE "Id" = {table.Id} FOR NO KEY UPDATE""", ct);

        if (await Overlapping(startsAt, endsAt).AnyAsync(r => r.TableId == table.Id, ct))
        {
            throw AlreadyReserved(table);
        }

        var reservation = new Reservation
        {
            Table = table,
            Customer = customer,
            StartsAt = startsAt,
            EndsAt = endsAt,
            PartySize = request.PartySize,
            Status = ReservationStatus.Confirmed
        };
        db.Reservations.Add(reservation);
        db.OutgoingEmails.Add(ReservationEmails.Confirmed(reservation, clock.GetUtcNow()));

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsExclusionViolation())
        {
            throw AlreadyReserved(table);
        }

        return await GetAsync(reservation.Id, ct);
    }

    /// <summary>Cancelling twice is harmless: the second call returns the same result.</summary>
    public async Task<ReservationResponse> CancelAsync(int id, CancellationToken ct)
    {
        var reservation = await Visible()
            .Include(r => r.Customer).Include(r => r.Table.Restaurant)
            .SingleOrDefaultAsync(r => r.Id == id, ct)
            ?? throw ApiException.NotFound("Reservation", id);

        if (reservation.Status != ReservationStatus.Cancelled)
        {
            if (reservation.StartsAt <= clock.GetUtcNow())
            {
                throw ApiException.RuleBroken("A reservation that has already started cannot be cancelled.");
            }

            reservation.Status = ReservationStatus.Cancelled;
            db.OutgoingEmails.Add(ReservationEmails.Cancelled(reservation, clock.GetUtcNow()));
            await db.SaveChangesAsync(ct);
        }

        return await GetAsync(id, ct);
    }

    public async Task<List<ReservationResponse>> ListForDayAsync(int restaurantId, DateOnly day, CancellationToken ct)
    {
        EnsureCanManage(restaurantId);
        if (day.Year is < 2000 or > 2100)
        {
            throw ApiException.RuleBroken("The date must be between the years 2000 and 2100.");
        }

        var restaurant = await FindRestaurantAsync(restaurantId, ct);
        var (from, to) = RestaurantClock.DayInUtc(day, restaurant.TimeZoneId);
        return await db.Reservations
            .Where(r => r.Table.RestaurantId == restaurantId && r.StartsAt >= from && r.StartsAt < to)
            .OrderBy(r => r.StartsAt).ThenBy(r => r.Id)
            .Select(ReservationResponse.Projection)
            .ToListAsync(ct);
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

    /// <summary>
    /// Reservations the caller may see. Others look like they do not exist, so ids reveal nothing.
    /// </summary>
    private IQueryable<Reservation> Visible() => currentUser.Role switch
    {
        UserRole.Admin => db.Reservations,
        UserRole.Staff => db.Reservations.Where(r => r.Table.RestaurantId == currentUser.RestaurantId),
        _ => db.Reservations.Where(r => r.CustomerId == currentUser.CustomerId)
    };

    private async Task<Customer> ResolveCustomerAsync(ReservationRequest request, int restaurantId, CancellationToken ct)
    {
        if (currentUser.Role == UserRole.Customer)
        {
            if (request.CustomerId is not null && request.CustomerId != currentUser.CustomerId)
            {
                throw ApiException.Forbidden("Customers can only book for themselves.");
            }

            return await db.Customers.SingleAsync(c => c.Id == currentUser.CustomerId, ct);
        }

        EnsureCanManage(restaurantId);
        var customerId = request.CustomerId ?? throw ApiException.RuleBroken("Say which customer the reservation is for.");
        return await db.Customers.FindAsync([customerId], ct) ?? throw ApiException.NotFound("Customer", customerId);
    }

    private static ApiException AlreadyReserved(Table table) =>
        ApiException.Conflict($"Table {table.Number} is already reserved for that time.");

    private void EnsureCanManage(int restaurantId)
    {
        if (!currentUser.CanManage(restaurantId))
        {
            throw ApiException.Forbidden("You do not work at this restaurant.");
        }
    }

    private async Task<Restaurant> FindRestaurantAsync(int id, CancellationToken ct) =>
        await db.Restaurants.FindAsync([id], ct) ?? throw ApiException.NotFound("Restaurant", id);
}
