using EVCharge.Api.Infrastructure;
using EVCharge.Core.Bookings;
using EVCharge.Core.Stations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>Finding stations, their sockets, and the driver's favourites.</summary>
[ApiController]
[Route("api/stations")]
[Authorize]
[Produces("application/json")]
public sealed class StationsController(IStationService stations, IAppointmentService appointments) : ControllerBase
{
    /// <summary>
    /// Stations matching the filters. Give latitude and longitude for nearest-first results with
    /// distances; add radiusKm to stay within a distance, or the four bounds for a map area.
    /// Repeat connectorTypes for several: <c>?connectorTypes=ccs2&amp;connectorTypes=type2</c>.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<Page<StationSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<Page<StationSummary>> Search([FromQuery] StationQuery query, CancellationToken ct) =>
        stations.SearchAsync(User.GetUserId(), query, ct);

    /// <summary>One station with its sockets. Latitude and longitude, if given, add the distance.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<StationDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StationDetail> Get(int id, [FromQuery] double? latitude, [FromQuery] double? longitude, CancellationToken ct) =>
        stations.GetAsync(User.GetUserId(), id, latitude, longitude, ct);

    /// <summary>
    /// When each connector is booked or charging on one local day (default today), for picking
    /// a free slot. Times are instants with an offset; the day is in the station's time zone.
    /// </summary>
    [HttpGet("{id:int}/schedule")]
    [ProducesResponseType<StationSchedule>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StationSchedule> Schedule(int id, [FromQuery] DateOnly? date, CancellationToken ct) =>
        appointments.GetScheduleAsync(id, date, ct);

    [HttpPut("{id:int}/favorite")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddFavorite(int id, CancellationToken ct)
    {
        await stations.AddFavoriteAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}/favorite")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveFavorite(int id, CancellationToken ct)
    {
        await stations.RemoveFavoriteAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}
