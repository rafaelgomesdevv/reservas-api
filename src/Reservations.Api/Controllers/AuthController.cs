using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Reservations.Api.Auth;
using Reservations.Api.Contracts;
using Reservations.Api.Services;

namespace Reservations.Api.Controllers;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting(AuthSetup.LoginRateLimit)]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(AccountService accounts) : ControllerBase
{
    /// <summary>Creates a customer account and signs in.</summary>
    [HttpPost("register")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Register(RegisterRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await accounts.RegisterAsync(request, ct));

    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<LoginResponse> Login(LoginRequest request, CancellationToken ct) =>
        await accounts.LoginAsync(request, ct);
}
