using Microsoft.EntityFrameworkCore;
using Reservations.Api.Auth;
using Reservations.Api.Contracts;
using Reservations.Api.Data;
using Reservations.Api.Domain;
using Reservations.Api.Infrastructure;

namespace Reservations.Api.Services;

/// <summary>Used by staff and administrators, for example when someone books by phone.</summary>
public class CustomerService(AppDbContext db, CurrentUser currentUser)
{
    /// <summary>Staff only see customers who have booked at their restaurant.</summary>
    public async Task<CustomerResponse> GetAsync(int id, CancellationToken ct)
    {
        var customer = await db.Customers.FindAsync([id], ct);
        if (customer is null || !await CanSeeAsync(id, ct))
        {
            throw ApiException.NotFound("Customer", id);
        }

        return CustomerResponse.From(customer);
    }

    /// <summary>Finds a customer by their exact email, which the caller must already know.</summary>
    public async Task<List<CustomerResponse>> FindByEmailAsync(string email, CancellationToken ct)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var customers = await db.Customers.AsNoTracking().Where(c => c.Email == normalized).ToListAsync(ct);
        return customers.ConvertAll(CustomerResponse.From);
    }

    public async Task<CustomerResponse> CreateAsync(CustomerRequest request, CancellationToken ct)
    {
        var customer = CreateEntity(request);
        db.Customers.Add(customer);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            throw ApiException.Conflict("A customer with this email already exists.");
        }

        return CustomerResponse.From(customer);
    }

    public static Customer CreateEntity(CustomerRequest request) => new()
    {
        Name = request.Name.Trim(),
        Email = request.Email.Trim().ToLowerInvariant(),
        Phone = request.Phone
    };

    private async Task<bool> CanSeeAsync(int customerId, CancellationToken ct) =>
        currentUser.Role == UserRole.Admin
        || await db.Reservations.AnyAsync(
            r => r.CustomerId == customerId && r.Table.RestaurantId == currentUser.RestaurantId, ct);
}
