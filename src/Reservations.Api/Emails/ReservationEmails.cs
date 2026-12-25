using System.Globalization;
using Reservations.Api.Domain;

namespace Reservations.Api.Emails;

/// <summary>Emails to customers, in Portuguese and in the restaurant's local time.</summary>
public static class ReservationEmails
{
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-PT");

    public static OutgoingEmail Confirmed(Reservation reservation, DateTimeOffset now) =>
        Create(reservation, now, "Reserva confirmada", "A tua reserva está confirmada.");

    public static OutgoingEmail Cancelled(Reservation reservation, DateTimeOffset now) =>
        Create(reservation, now, "Reserva cancelada", "A tua reserva foi cancelada.");

    private static OutgoingEmail Create(Reservation reservation, DateTimeOffset now, string title, string message)
    {
        var restaurant = reservation.Table.Restaurant;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
        var when = TimeZoneInfo.ConvertTime(reservation.StartsAt, zone).ToString("d 'de' MMMM 'de' yyyy, HH:mm", Portuguese);

        return new OutgoingEmail
        {
            To = reservation.Customer.Email,
            Subject = $"{title}: {restaurant.Name}",
            Body = $"""
                Olá, {reservation.Customer.Name}.

                {message}

                Restaurante: {restaurant.Name}
                Data: {when}
                Pessoas: {reservation.PartySize}
                Mesa: {reservation.Table.Number}
                """,
            NextAttemptAt = now
        };
    }
}
