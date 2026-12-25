using System.ComponentModel.DataAnnotations;
using Reservations.Api.Domain;

namespace Reservations.Api.Contracts;

public record ReservationRequest
{
    public required int TableId { get; init; }

    public required int CustomerId { get; init; }

    /// <summary>ISO 8601 with offset, e.g. 2027-03-12T20:00:00+00:00.</summary>
    public required DateTimeOffset StartsAt { get; init; }

    [Range(1, 50)]
    public required int PartySize { get; init; }
}

public record ReservationResponse(
    int Id, int TableId, int CustomerId, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int PartySize, ReservationStatus Status)
{
    public static ReservationResponse From(Reservation r) =>
        new(r.Id, r.TableId, r.CustomerId, r.StartsAt, r.EndsAt, r.PartySize, r.Status);
}
