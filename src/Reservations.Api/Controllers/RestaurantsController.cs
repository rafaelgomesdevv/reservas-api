using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Reservations.Api.Contracts;
using Reservations.Api.Domain;
using Reservations.Api.Services;

namespace Reservations.Api.Controllers;

[ApiController]
[Route("api/restaurants")]
[Produces("application/json")]
public class RestaurantsController(
    RestaurantService restaurants, ReservationService reservations, AccountService accounts) : ControllerBase
{
    [HttpGet, AllowAnonymous]
    [ProducesResponseType<PagedResponse<RestaurantResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResponse<RestaurantResponse>> List([FromQuery] PageRequest paging, CancellationToken ct) =>
        await restaurants.ListAsync(paging, ct);

    [HttpGet("{id:int}"), AllowAnonymous]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RestaurantResponse> Get(int id, CancellationToken ct) => await restaurants.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = nameof(UserRole.Admin))]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RestaurantResponse>> Create(RestaurantRequest request, CancellationToken ct)
    {
        var created = await restaurants.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}"), Authorize(Roles = nameof(UserRole.Admin))]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RestaurantResponse> Update(int id, RestaurantRequest request, CancellationToken ct) =>
        await restaurants.UpdateAsync(id, request, ct);

    [HttpGet("{id:int}/tables"), AllowAnonymous]
    [ProducesResponseType<List<TableResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<List<TableResponse>> ListTables(int id, CancellationToken ct) =>
        await restaurants.ListTablesAsync(id, ct);

    [HttpPost("{id:int}/tables"), Authorize(Roles = nameof(UserRole.Admin))]
    [ProducesResponseType<TableResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TableResponse>> AddTable(int id, TableRequest request, CancellationToken ct)
    {
        var created = await restaurants.AddTableAsync(id, request, ct);
        return CreatedAtAction(nameof(ListTables), new { id }, created);
    }

    /// <summary>Tables free at the given time that fit the party.</summary>
    [HttpGet("{id:int}/availability"), AllowAnonymous]
    [ProducesResponseType<List<TableResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<List<TableResponse>> Availability(
        int id,
        [FromQuery, Required] DateTimeOffset? startsAt,
        [FromQuery, Required, Range(1, 50)] int? partySize,
        CancellationToken ct) =>
        await reservations.FindFreeTablesAsync(id, startsAt!.Value, partySize!.Value, ct);

    /// <summary>Creates a login for someone who works at this restaurant.</summary>
    [HttpPost("{id:int}/staff"), Authorize(Roles = nameof(UserRole.Admin))]
    [ProducesResponseType<StaffResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffResponse>> AddStaff(int id, StaffRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await accounts.CreateStaffAsync(id, request, ct));

    /// <summary>Reservations starting on a calendar day, in the restaurant's time zone.</summary>
    [HttpGet("{id:int}/reservations"), Authorize(Roles = $"{nameof(UserRole.Staff)},{nameof(UserRole.Admin)}")]
    [ProducesResponseType<List<ReservationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<List<ReservationResponse>> ListReservations(
        int id, [FromQuery, Required] DateOnly? date, CancellationToken ct) =>
        await reservations.ListForDayAsync(id, date!.Value, ct);
}
