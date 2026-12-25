using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Reservations.Api.Auth;

public class JwtOptions
{
    public const string Issuer = "reservations-api";

    /// <summary>Secret used to sign tokens. HMAC-SHA256 needs at least 32 bytes.</summary>
    [Required, MinLength(32)]
    public string Key { get; set; } = "";

    [Range(1, 1440)]
    public int ExpiresInMinutes { get; set; } = 60;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));
}
