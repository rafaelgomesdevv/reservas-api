using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Reservations.Api.Auth;
using Reservations.Api.Contracts;
using Reservations.Api.Data;
using Reservations.Api.Domain;
using Reservations.Api.Infrastructure;

namespace Reservations.Api.Services;

public class AccountService(AppDbContext db, IPasswordHasher<User> hasher, TokenIssuer tokens)
{
    // Verified when the email is unknown, so that the response takes as long as for a real account.
    private static readonly User Nobody = new() { Email = "" };
    private static readonly string NobodysHash = new PasswordHasher<User>().HashPassword(Nobody, Guid.NewGuid().ToString());

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);
        var result = hasher.VerifyHashedPassword(user ?? Nobody, user?.PasswordHash ?? NobodysHash, request.Password);

        if (user is null || result == PasswordVerificationResult.Failed)
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, "The email or password is incorrect.");
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
            await db.SaveChangesAsync(ct);
        }

        return CreateLogin(user);
    }

    public async Task<LoginResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var customer = CustomerService.CreateEntity(request);
        var user = new User { Email = customer.Email, Role = UserRole.Customer, Customer = customer };
        await SaveNewAsync(user, request.Password, ct);
        return CreateLogin(user);
    }

    public async Task<StaffResponse> CreateStaffAsync(int restaurantId, StaffRequest request, CancellationToken ct)
    {
        if (!await db.Restaurants.AnyAsync(r => r.Id == restaurantId, ct))
        {
            throw ApiException.NotFound("Restaurant", restaurantId);
        }

        var user = new User
        {
            Email = request.Email.Trim().ToLowerInvariant(),
            Role = UserRole.Staff,
            RestaurantId = restaurantId
        };
        await SaveNewAsync(user, request.Password, ct);
        return new StaffResponse(user.Id, user.Email, restaurantId);
    }

    private async Task SaveNewAsync(User user, string password, CancellationToken ct)
    {
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            throw ApiException.Conflict("This email is already in use.");
        }
    }

    private LoginResponse CreateLogin(User user)
    {
        var (token, expiresAt) = tokens.Issue(user);
        return new LoginResponse(token, expiresAt, user.Role, user.RestaurantId);
    }
}
