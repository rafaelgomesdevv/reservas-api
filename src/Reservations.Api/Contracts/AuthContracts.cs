using System.ComponentModel.DataAnnotations;
using Reservations.Api.Domain;

namespace Reservations.Api.Contracts;

public record RegisterRequest : CustomerRequest
{
    [Required, StringLength(128, MinimumLength = 8)]
    public required string Password { get; init; }
}

public record LoginRequest
{
    [Required, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(128)]
    public required string Password { get; init; }
}

public record StaffRequest
{
    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(128, MinimumLength = 8)]
    public required string Password { get; init; }
}

public record StaffResponse(int Id, string Email, int RestaurantId);

/// <param name="RestaurantId">Only for staff: the restaurant they work at.</param>
public record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, UserRole Role, int? RestaurantId);
