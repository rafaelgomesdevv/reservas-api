using Microsoft.EntityFrameworkCore;
using Reservations.Api.Contracts;
using Reservations.Api.Data;
using Reservations.Api.Domain;
using Reservations.Api.Infrastructure;

namespace Reservations.Api.Services;

public class CustomerService(AppDbContext db)
{
    public async Task<CustomerResponse> GetAsync(int id, CancellationToken ct)
    {
        var customer = await db.Customers.FindAsync([id], ct) ?? throw ApiException.NotFound("Customer", id);
        return CustomerResponse.From(customer);
    }

    public async Task<CustomerResponse> CreateAsync(CustomerRequest request, CancellationToken ct)
    {
        var customer = new Customer
        {
            Name = request.Name.Trim(),
            Email = request.Email.Trim().ToLowerInvariant(),
            Phone = request.Phone
        };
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
}
