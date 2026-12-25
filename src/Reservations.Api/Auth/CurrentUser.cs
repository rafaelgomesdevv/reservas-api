using System.Globalization;
using System.Security.Claims;
using Reservations.Api.Domain;

namespace Reservations.Api.Auth;

/// <summary>Who is making the request, read from the token.</summary>
public class CurrentUser(IHttpContextAccessor accessor)
{
    public const string RoleClaim = "role";
    public const string CustomerIdClaim = "customer_id";
    public const string RestaurantIdClaim = "restaurant_id";

    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User ?? throw new InvalidOperationException("There is no current request.");

    public UserRole Role => Enum.Parse<UserRole>(
        Principal.FindFirstValue(RoleClaim) ?? throw new InvalidOperationException("The request is not authenticated."));

    public int? CustomerId => ReadId(CustomerIdClaim);

    public int? RestaurantId => ReadId(RestaurantIdClaim);

    public bool CanManage(int restaurantId) =>
        Role == UserRole.Admin || (Role == UserRole.Staff && RestaurantId == restaurantId);

    private int? ReadId(string claim) =>
        Principal.FindFirstValue(claim) is { } value ? int.Parse(value, CultureInfo.InvariantCulture) : null;
}
