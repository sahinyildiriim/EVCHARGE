using EVCharge.Api.Infrastructure;
using EVCharge.Core.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>The signed-in driver's billing details and charging statistics.</summary>
[ApiController]
[Route("api/me")]
[Authorize]
[Produces("application/json")]
public sealed class MeRecordsController(IBillingProfileService billing, IStatisticsService statistics) : ControllerBase
{
    /// <summary>Who invoices are made out to, or 204 before it is filled in.</summary>
    [HttpGet("billing")]
    [ProducesResponseType<BillingProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetBilling(CancellationToken ct) =>
        await billing.GetAsync(User.GetUserId(), ct) is { } profile ? Ok(profile) : NoContent();

    [HttpPut("billing")]
    [ProducesResponseType<BillingProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<BillingProfileDto> SaveBilling(SaveBillingProfileRequest request, CancellationToken ct) =>
        billing.SaveAsync(User.GetUserId(), request, ct);

    /// <summary>Monthly energy, spending and charge counts, oldest month first (default the last 6).</summary>
    [HttpGet("statistics")]
    public Task<ChargingStatistics> Statistics([FromQuery] int months = 6, CancellationToken ct = default) =>
        statistics.GetAsync(User.GetUserId(), months, ct);
}
