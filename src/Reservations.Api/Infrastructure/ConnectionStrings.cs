using Npgsql;

namespace Reservations.Api.Infrastructure;

public static class ConnectionStrings
{
    /// <summary>
    /// Hosting providers show PostgreSQL addresses as postgresql:// URLs, which Npgsql does not read.
    /// Any other text is returned as it is.
    /// </summary>
    public static string FromUrl(string value)
    {
        if (!value.StartsWith("postgresql://", StringComparison.Ordinal) && !value.StartsWith("postgres://", StringComparison.Ordinal))
        {
            return value;
        }

        var url = new Uri(value);
        var credentials = url.UserInfo.Split(':', 2);
        return new NpgsqlConnectionStringBuilder
        {
            Host = url.Host,
            Port = url.Port > 0 ? url.Port : NpgsqlConnection.DefaultPort,
            Database = Uri.UnescapeDataString(url.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = Uri.UnescapeDataString(credentials.ElementAtOrDefault(1) ?? ""),
            // Stricter than the usual sslmode=require, which does not check who is answering.
            SslMode = SslMode.VerifyFull
        }.ConnectionString;
    }
}
