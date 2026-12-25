namespace Reservations.Api.Infrastructure;

/// <summary>An expected failure whose message is safe to show to the caller.</summary>
public class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static ApiException NotFound(string what, int id) =>
        new(StatusCodes.Status404NotFound, $"{what} {id} was not found.");

    public static ApiException Forbidden(string message) =>
        new(StatusCodes.Status403Forbidden, message);

    public static ApiException Conflict(string message) =>
        new(StatusCodes.Status409Conflict, message);

    /// <summary>The request is well formed but breaks a business rule.</summary>
    public static ApiException RuleBroken(string message) =>
        new(StatusCodes.Status422UnprocessableEntity, message);
}
