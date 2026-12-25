using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Reservations.Api.Domain;

namespace Reservations.Api.Data;

/// <summary>Brings the database up to date and creates the first accounts.</summary>
public class DatabaseInitializer(
    AppDbContext db, IPasswordHasher<User> hasher, IConfiguration configuration, TimeProvider clock)
{
    private const string DemoStaffEmail = "staff@demo.example";
    private const string DemoCustomerEmail = "ana@demo.example";

    public async Task RunAsync()
    {
        // EF Core takes a database lock here, so several instances can start together.
        await db.Database.MigrateAsync();
        await AddAdminAsync();

        if (configuration.GetValue<bool>("SeedDemoData"))
        {
            if (!await db.Restaurants.AnyAsync())
            {
                await AddDemoDataAsync();
            }

            await AddDemoReservationsAsync();
        }
    }

    /// <summary>Nobody can sign up as administrator, so the first one comes from configuration.</summary>
    private async Task AddAdminAsync()
    {
        var email = configuration["Admin:Email"]?.Trim().ToLowerInvariant();
        var password = configuration["Admin:Password"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password) || await db.Users.AnyAsync(u => u.Role == UserRole.Admin))
        {
            return;
        }

        db.Users.Add(CreateUser(email, password, UserRole.Admin));
        await db.SaveChangesAsync();
    }

    private async Task AddDemoDataAsync()
    {
        const string password = "demo-password";
        var restaurant = new Restaurant
        {
            Name = "Tasca do Zé",
            TimeZoneId = "Europe/Lisbon",
            OpensAt = new TimeOnly(12, 0),
            ClosesAt = new TimeOnly(23, 0),
            ReservationMinutes = 90
        };
        restaurant.Tables.AddRange(
            new[] { 2, 2, 4, 4, 6, 8 }.Select((capacity, index) => new Table { Number = index + 1, Capacity = capacity }));

        var staff = CreateUser(DemoStaffEmail, password, UserRole.Staff);
        staff.Restaurant = restaurant;

        var customer = CreateUser(DemoCustomerEmail, password, UserRole.Customer);
        customer.Customer = new Customer { Name = "Ana Demo", Email = customer.Email };

        db.AddRange(restaurant, staff, customer);
        await db.SaveChangesAsync();
    }

    /// <summary>Gives the demo restaurant something to show today, unless it already has reservations.</summary>
    private async Task AddDemoReservationsAsync()
    {
        var restaurant = await db.Users.Where(u => u.Email == DemoStaffEmail).Select(u => u.Restaurant).SingleOrDefaultAsync();
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Email == DemoCustomerEmail);
        if (restaurant is null || customer is null)
        {
            return;
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
        var (from, to) = RestaurantClock.DayInUtc(today, restaurant.TimeZoneId);
        if (await db.Reservations.AnyAsync(r => r.Table.RestaurantId == restaurant.Id && r.StartsAt >= from && r.StartsAt < to))
        {
            return;
        }

        var tables = await db.Tables.Where(t => t.RestaurantId == restaurant.Id).OrderBy(t => t.Number).Take(4).ToListAsync();
        TimeOnly[] times = [new(13, 0), new(20, 0), new(20, 30), new(21, 0)];
        foreach (var (table, time) in tables.Zip(times))
        {
            var local = today.ToDateTime(time);
            var startsAt = new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
            db.Reservations.Add(new Reservation
            {
                Table = table,
                Customer = customer,
                StartsAt = startsAt,
                EndsAt = startsAt.AddMinutes(restaurant.ReservationMinutes),
                PartySize = table.Capacity,
                Status = ReservationStatus.Confirmed
            });
        }

        await db.SaveChangesAsync();
    }

    private User CreateUser(string email, string password, UserRole role)
    {
        var user = new User { Email = email, Role = role };
        user.PasswordHash = hasher.HashPassword(user, password);
        return user;
    }
}
