using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Reservations.Api.Contracts;
using Reservations.Api.Services;

namespace Reservations.Api.Controllers;

[ApiController]
[Route("api/restaurants")]
[Produces("application/json")]
public class RestaurantsController(RestaurantService restaurants, ReservationService reservations) : ControllerBase
{
    [HttpGet]
    public async Task<List<RestaurantResponse>> List(CancellationToken ct) => await restaurants.ListAsync(ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RestaurantResponse> Get(int id, CancellationToken ct) => await restaurants.GetAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RestaurantResponse>> Create(RestaurantRequest request, CancellationToken ct)
    {
        var created = await restaurants.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RestaurantResponse> Update(int id, RestaurantRequest request, CancellationToken ct) =>
        await restaurants.UpdateAsync(id, request, ct);

    [HttpGet("{id:int}/tables")]
    [ProducesResponseType<List<TableResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<List<TableResponse>> ListTables(int id, CancellationToken ct) =>
        await restaurants.ListTablesAsync(id, ct);

    [HttpPost("{id:int}/tables")]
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
    [HttpGet("{id:int}/availability")]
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

    /// <summary>Reservations starting on a calendar day, in the restaurant's time zone.</summary>
    [HttpGet("{id:int}/reservations")]
    [ProducesResponseType<List<ReservationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<List<ReservationResponse>> ListReservations(
        int id, [FromQuery, Required] DateOnly? date, CancellationToken ct) =>
        await reservations.ListForDayAsync(id, date!.Value, ct);
}
