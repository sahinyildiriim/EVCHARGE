using EVCharge.Api.Infrastructure;
using EVCharge.Core.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>The signed-in driver's vehicles.</summary>
[ApiController]
[Route("api/vehicles")]
[Authorize]
[Produces("application/json")]
public sealed class VehiclesController(IVehicleService vehicles) : ControllerBase
{
    /// <summary>The driver's vehicles, the default one first.</summary>
    [HttpGet]
    public Task<IReadOnlyList<VehicleDto>> List(CancellationToken ct) =>
        vehicles.ListAsync(User.GetUserId(), ct);

    /// <summary>Adds a vehicle. The first one becomes the default.</summary>
    [HttpPost]
    [ProducesResponseType<VehicleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add(SaveVehicleRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await vehicles.AddAsync(User.GetUserId(), request, ct));

    [HttpPut("{id:int}")]
    [ProducesResponseType<VehicleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<VehicleDto> Update(int id, SaveVehicleRequest request, CancellationToken ct) =>
        vehicles.UpdateAsync(User.GetUserId(), id, request, ct);

    /// <summary>Removes a vehicle. If it was the default, the oldest remaining one takes over.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await vehicles.DeleteAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/default")]
    [ProducesResponseType<VehicleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<VehicleDto> SetDefault(int id, CancellationToken ct) =>
        vehicles.SetDefaultAsync(User.GetUserId(), id, ct);
}
