using Microsoft.AspNetCore.HttpOverrides;

namespace Reservations.Api.Infrastructure;

public static class ClientAddress
{
    /// <summary>
    /// Behind a proxy every request seems to come from the proxy, so visitors would share one login limit.
    /// "ClientAddressHeader" names the header with the real address. It must be one that the proxy always
    /// overwrites: anything else can be forged to get around the limit.
    /// </summary>
    public static void UseClientAddressHeader(this WebApplication app)
    {
        if (app.Configuration["ClientAddressHeader"] is not { Length: > 0 } header)
        {
            return;
        }

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor,
            ForwardedForHeaderName = header
        };

        // The proxy's own addresses are not known in advance.
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        app.UseForwardedHeaders(options);
    }
}
