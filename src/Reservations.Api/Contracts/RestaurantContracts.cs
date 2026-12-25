using System.ComponentModel.DataAnnotations;
using Reservations.Api.Domain;

namespace Reservations.Api.Contracts;

public record RestaurantRequest
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [Required, TimeZoneId]
    public string TimeZoneId { get; init; } = "Europe/Lisbon";

    public required TimeOnly OpensAt { get; init; }

    public required TimeOnly ClosesAt { get; init; }

    [Range(15, 480)]
    public int ReservationMinutes { get; init; } = 90;
}

public record RestaurantResponse(
    int Id, string Name, string TimeZoneId, TimeOnly OpensAt, TimeOnly ClosesAt, int ReservationMinutes)
{
    public static RestaurantResponse From(Restaurant r) =>
        new(r.Id, r.Name, r.TimeZoneId, r.OpensAt, r.ClosesAt, r.ReservationMinutes);
}

public record TableRequest
{
    [Range(1, 10_000)]
    public required int Number { get; init; }

    [Range(1, 50)]
    public required int Capacity { get; init; }
}

public record TableResponse(int Id, int Number, int Capacity)
{
    public static TableResponse From(Table t) => new(t.Id, t.Number, t.Capacity);
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class TimeZoneIdAttribute() : ValidationAttribute("The {0} field must be an IANA time zone, such as Europe/Lisbon.")
{
    public override bool IsValid(object? value) =>
        value is null || (value is string id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out _));
}
