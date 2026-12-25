using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reservations.Api.Data;
using Reservations.Api.Emails;

namespace Reservations.Tests;

// Each test gets its own database, because the queue is shared by everything in it.
public sealed class EmailTests : IAsyncLifetime
{
    private readonly ApiFactory factory = new();

    [Fact]
    public async Task Booking_and_cancelling_each_send_one_email_in_local_time()
    {
        var scenario = await Scenario.CreateAsync(factory);
        // 19:00 UTC is 20:00 in Lisbon in July.
        var id = await Scenario.IdOf(await scenario.ReserveAsync("2027-07-01T19:00:00Z"));
        await scenario.Customer.PostAsync($"/api/reservations/{id}/cancel", null);
        await scenario.Customer.PostAsync($"/api/reservations/{id}/cancel", null);

        var inbox = new FakeInbox();
        await SendAllAsync(inbox);

        Assert.Equal(["Reserva confirmada: Tasca", "Reserva cancelada: Tasca"], inbox.Received.Select(e => e.Subject));
        Assert.Contains("1 de julho de 2027, 20:00", inbox.Received[0].Body);
        Assert.Equal(0, await CountQueuedAsync());
    }

    [Fact]
    public async Task Rejected_reservation_sends_nothing()
    {
        var scenario = await Scenario.CreateAsync(factory);
        await scenario.ReserveAsync("2027-03-12T20:00:00Z");

        Assert.Equal(HttpStatusCode.Conflict, (await scenario.ReserveAsync("2027-03-12T20:00:00Z")).StatusCode);

        Assert.Equal(1, await CountQueuedAsync());
    }

    [Fact]
    public async Task Failed_email_is_kept_for_a_later_attempt()
    {
        var scenario = await Scenario.CreateAsync(factory);
        await scenario.ReserveAsync("2027-03-12T20:00:00Z");

        await SendAllAsync(new FakeInbox { IsDown = true });

        await using var scope = factory.Services.CreateAsyncScope();
        var email = await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutgoingEmails.SingleAsync();
        Assert.Equal(1, email.Attempts);
        Assert.Equal(ApiFactory.Now.AddMinutes(2), email.NextAttemptAt);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => ((IAsyncLifetime)factory).DisposeAsync();

    private async Task SendAllAsync(IEmailSender sender)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var queue = ActivatorUtilities.CreateInstance<EmailQueue>(scope.ServiceProvider, sender);
        while (await queue.SendNextAsync(CancellationToken.None))
        {
        }
    }

    private async Task<int> CountQueuedAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutgoingEmails.CountAsync();
    }

    private sealed class FakeInbox : IEmailSender
    {
        public bool IsDown { get; init; }
        public List<OutgoingEmail> Received { get; } = [];

        public Task SendAsync(OutgoingEmail email, CancellationToken ct)
        {
            if (IsDown)
            {
                throw new IOException("The mail server is down.");
            }

            Received.Add(email);
            return Task.CompletedTask;
        }
    }
}
