namespace Reservations.Api.Emails;

/// <summary>
/// An email waiting to be sent. It is saved in the same transaction as the reservation, so neither
/// can exist without the other, and it is deleted once sent.
/// </summary>
public class OutgoingEmail
{
    public int Id { get; set; }
    public required string To { get; set; }
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
}
