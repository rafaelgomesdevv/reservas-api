using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Reservations.Api.Domain;

namespace Reservations.Api.Data;

/// <summary>Brings the database up to date and creates the first accounts.</summary>
public class DatabaseInitializer(AppDbContext db, IPasswordHasher<User> hasher, IConfiguration configuration)
{
    public async Task RunAsync()
    {
        // EF Core takes a database lock here, so several instances can start together.
        await db.Database.MigrateAsync();
        await AddAdminAsync();

        if (configuration.GetValue<bool>("SeedDemoData") && !await db.Restaurants.AnyAsync())
        {
            await AddDemoDataAsync();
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

        var staff = CreateUser("staff@demo.example", password, UserRole.Staff);
        staff.Restaurant = restaurant;

        var customer = CreateUser("ana@demo.example", password, UserRole.Customer);
        customer.Customer = new Customer { Name = "Ana Demo", Email = customer.Email };

        db.AddRange(restaurant, staff, customer);
        await db.SaveChangesAsync();
    }

    private User CreateUser(string email, string password, UserRole role)
    {
        var user = new User { Email = email, Role = role };
        user.PasswordHash = hasher.HashPassword(user, password);
        return user;
    }
}
