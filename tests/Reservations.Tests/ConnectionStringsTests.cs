using Npgsql;
using Reservations.Api.Infrastructure;

namespace Reservations.Tests;

public class ConnectionStringsTests
{
    [Fact]
    public void Url_is_converted()
    {
        var result = new NpgsqlConnectionStringBuilder(ConnectionStrings.FromUrl(
            "postgresql://alex:p%40ss%3Aword@db.example.com/shop?sslmode=require&channel_binding=require"));

        Assert.Equal(("db.example.com", 5432, "shop"), (result.Host, result.Port, result.Database));
        Assert.Equal(("alex", "p@ss:word"), (result.Username, result.Password));
        Assert.Equal(SslMode.VerifyFull, result.SslMode);
    }

    [Fact]
    public void Keywords_are_left_alone()
    {
        const string keywords = "Host=localhost;Database=reservations";

        Assert.Equal(keywords, ConnectionStrings.FromUrl(keywords));
    }
}
