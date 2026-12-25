using System.ComponentModel.DataAnnotations;
using Reservations.Api.Domain;

namespace Reservations.Api.Contracts;

public record CustomerRequest
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Phone, StringLength(20)]
    public string? Phone { get; init; }
}

public record CustomerResponse(int Id, string Name, string Email, string? Phone)
{
    public static CustomerResponse From(Customer c) => new(c.Id, c.Name, c.Email, c.Phone);
}
