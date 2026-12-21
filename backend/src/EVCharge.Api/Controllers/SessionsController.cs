using EVCharge.Api.Infrastructure;
using EVCharge.Core.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>The driver's charging sessions (simulated).</summary>
[ApiController]
[Route("api/sessions")]
[Authorize]
[Produces("application/json")]
public sealed class SessionsController(IChargingSessionService sessions) : ControllerBase
{
    /// <summary>Newest first.</summary>
    [HttpGet]
    public Task<IReadOnlyList<SessionDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        sessions.ListAsync(User.GetUserId(), page, pageSize, ct);

    /// <summary>The session charging now, or 204 when there is none.</summary>
    [HttpGet("active")]
    [ProducesResponseType<SessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Active(CancellationToken ct) =>
        await sessions.GetActiveAsync(User.GetUserId(), ct) is { } session ? Ok(session) : NoContent();

    [HttpGet("{id:int}")]
    [ProducesResponseType<SessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SessionDto> Get(int id, CancellationToken ct) => sessions.GetAsync(User.GetUserId(), id, ct);

    /// <summary>Starts charging, from the driver's appointment on the connector or as a walk-in.</summary>
    [HttpPost]
    [ProducesResponseType<SessionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start(StartSessionRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sessions.StartAsync(User.GetUserId(), request, ct));

    /// <summary>Stops charging. The session is then "awaitingPayment" (or "paid" when nothing was used).</summary>
    [HttpPost("{id:int}/stop")]
    [ProducesResponseType<SessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SessionDto> Stop(int id, CancellationToken ct) => sessions.StopAsync(User.GetUserId(), id, ct);

    /// <summary>Pays a stopped session with the chosen card. A declined card leaves paymentStatus "failed".</summary>
    [HttpPost("{id:int}/pay")]
    [ProducesResponseType<SessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SessionDto> Pay(int id, PaySessionRequest request, CancellationToken ct) =>
        sessions.PayAsync(User.GetUserId(), id, request.CardId, ct);
}
