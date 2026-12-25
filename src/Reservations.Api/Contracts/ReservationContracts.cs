using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Reservations.Api.Domain;

namespace Reservations.Api.Contracts;

public record ReservationRequest
{
    public required int TableId { get; init; }

    /// <summary>Required for staff. Customers leave it out: they always book for themselves.</summary>
    public int? CustomerId { get; init; }

    /// <summary>ISO 8601 with offset, e.g. 2027-03-12T20:00:00+00:00.</summary>
    public required DateTimeOffset StartsAt { get; init; }

    [Range(1, 50)]
    public required int PartySize { get; init; }
}

public record ReservationResponse(
    int Id,
    int RestaurantId,
    string RestaurantName,
    int TableId,
    int TableNumber,
    int CustomerId,
    string CustomerName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int PartySize,
    ReservationStatus Status)
{
    /// <summary>An expression, so that the database only returns these columns.</summary>
    public static readonly Expression<Func<Reservation, ReservationResponse>> Projection = r => new ReservationResponse(
        r.Id, r.Table.RestaurantId, r.Table.Restaurant.Name, r.TableId, r.Table.Number,
        r.CustomerId, r.Customer.Name, r.StartsAt, r.EndsAt, r.PartySize, r.Status);
}
