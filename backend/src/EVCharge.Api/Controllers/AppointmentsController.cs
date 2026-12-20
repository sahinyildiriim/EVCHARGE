using EVCharge.Api.Infrastructure;
using EVCharge.Core.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>The driver's appointments.</summary>
[ApiController]
[Route("api/appointments")]
[Authorize]
[Produces("application/json")]
public sealed class AppointmentsController(IAppointmentService appointments) : ControllerBase
{
    /// <summary>Upcoming (soonest first) or past (newest first) appointments.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AppointmentDto>> List([FromQuery] AppointmentScope scope = AppointmentScope.Upcoming, CancellationToken ct = default) =>
        appointments.ListAsync(User.GetUserId(), scope, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AppointmentDto> Get(int id, CancellationToken ct) => appointments.GetAsync(User.GetUserId(), id, ct);

    /// <summary>Books a connector and charges the reservation fee to the card.</summary>
    [HttpPost]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateAppointmentRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await appointments.CreateAsync(User.GetUserId(), request, ct));

    /// <summary>Cancels; the fee is refunded when cancelled early enough.</summary>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<CancelAppointmentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<CancelAppointmentResult> Cancel(int id, CancellationToken ct) => appointments.CancelAsync(User.GetUserId(), id, ct);
}
