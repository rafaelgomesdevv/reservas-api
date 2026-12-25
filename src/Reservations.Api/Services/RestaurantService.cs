using Microsoft.EntityFrameworkCore;
using Reservations.Api.Contracts;
using Reservations.Api.Data;
using Reservations.Api.Domain;
using Reservations.Api.Infrastructure;

namespace Reservations.Api.Services;

public class RestaurantService(AppDbContext db)
{
    public async Task<PagedResponse<RestaurantResponse>> ListAsync(PageRequest paging, CancellationToken ct) =>
        await db.Restaurants.OrderBy(r => r.Name).ThenBy(r => r.Id)
            .Select(r => new RestaurantResponse(
                r.Id, r.Name, r.TimeZoneId, r.OpensAt, r.ClosesAt, r.ReservationMinutes))
            .ToPageAsync(paging, ct);

    public async Task<RestaurantResponse> GetAsync(int id, CancellationToken ct) =>
        RestaurantResponse.From(await FindAsync(id, ct));

    public async Task<RestaurantResponse> CreateAsync(RestaurantRequest request, CancellationToken ct)
    {
        var restaurant = new Restaurant
        {
            Name = request.Name.Trim(),
            TimeZoneId = request.TimeZoneId,
            OpensAt = request.OpensAt,
            ClosesAt = request.ClosesAt,
            ReservationMinutes = request.ReservationMinutes
        };

        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync(ct);
        return RestaurantResponse.From(restaurant);
    }

    /// <summary>Existing reservations keep the times they were made with.</summary>
    public async Task<RestaurantResponse> UpdateAsync(int id, RestaurantRequest request, CancellationToken ct)
    {
        var restaurant = await FindAsync(id, ct);
        restaurant.Name = request.Name.Trim();
        restaurant.TimeZoneId = request.TimeZoneId;
        restaurant.OpensAt = request.OpensAt;
        restaurant.ClosesAt = request.ClosesAt;
        restaurant.ReservationMinutes = request.ReservationMinutes;

        await db.SaveChangesAsync(ct);
        return RestaurantResponse.From(restaurant);
    }

    public async Task<List<TableResponse>> ListTablesAsync(int restaurantId, CancellationToken ct)
    {
        await FindAsync(restaurantId, ct);
        var tables = await db.Tables.AsNoTracking()
            .Where(t => t.RestaurantId == restaurantId)
            .OrderBy(t => t.Number)
            .ToListAsync(ct);
        return tables.ConvertAll(TableResponse.From);
    }

    public async Task<TableResponse> AddTableAsync(int restaurantId, TableRequest request, CancellationToken ct)
    {
        await FindAsync(restaurantId, ct);
        var table = new Table { RestaurantId = restaurantId, Number = request.Number, Capacity = request.Capacity };
        db.Tables.Add(table);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            throw ApiException.Conflict($"Table number {request.Number} already exists in this restaurant.");
        }

        return TableResponse.From(table);
    }

    private async Task<Restaurant> FindAsync(int id, CancellationToken ct) =>
        await db.Restaurants.FindAsync([id], ct) ?? throw ApiException.NotFound("Restaurant", id);
}
