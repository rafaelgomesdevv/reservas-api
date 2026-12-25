using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Reservations.Api.Domain;

namespace Reservations.Api.Auth;

public class TokenIssuer(IOptions<JwtOptions> options, TimeProvider clock)
{
    public (string Token, DateTimeOffset ExpiresAt) Issue(User user)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(options.Value.ExpiresInMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(CurrentUser.RoleClaim, user.Role.ToString())
        };
        AddId(CurrentUser.CustomerIdClaim, user.CustomerId);
        AddId(CurrentUser.RestaurantIdClaim, user.RestaurantId);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtOptions.Issuer,
            Audience = JwtOptions.Issuer,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(options.Value.SigningKey, SecurityAlgorithms.HmacSha256)
        });
        return (token, expiresAt);

        void AddId(string claim, int? id)
        {
            if (id is not null)
            {
                claims.Add(new Claim(claim, id.Value.ToString(CultureInfo.InvariantCulture)));
            }
        }
    }
}
