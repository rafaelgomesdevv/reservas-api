using Microsoft.EntityFrameworkCore;
using Reservations.Api.Data;

namespace Reservations.Api.Emails;

/// <summary>
/// Sends queued emails one at a time. If the process stops between sending and committing, the email
/// goes out again: a repeated confirmation is better than a missing one.
/// </summary>
public class EmailQueue(AppDbContext db, IEmailSender sender, TimeProvider clock, ILogger<EmailQueue> logger)
{
    public const int MaxAttempts = 5;

    /// <returns>False when there is nothing to send right now.</returns>
    public async Task<bool> SendNextAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // SKIP LOCKED lets several instances of the API share the queue without sending twice.
        var email = await db.OutgoingEmails.FromSql(
            $"""
            SELECT * FROM "OutgoingEmails"
            WHERE "Attempts" < {MaxAttempts} AND "NextAttemptAt" <= {now}
            ORDER BY "NextAttemptAt", "Id"
            LIMIT 1
            FOR UPDATE SKIP LOCKED
            """).AsTracking().SingleOrDefaultAsync(ct);

        if (email is null)
        {
            return false;
        }

        try
        {
            await sender.SendAsync(email, ct);
            db.OutgoingEmails.Remove(email);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            email.Attempts++;
            email.NextAttemptAt = now.AddMinutes(Math.Pow(2, email.Attempts));
            logger.LogWarning(e, "Email {EmailId} failed, attempt {Attempt} of {MaxAttempts}", email.Id, email.Attempts, MaxAttempts);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}
