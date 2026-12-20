using EVCharge.Api.Infrastructure;
using EVCharge.Core.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>The driver's RFID cards. Stored only: no charger reads them yet.</summary>
[ApiController]
[Route("api/rfid-cards")]
[Authorize]
[Produces("application/json")]
public sealed class RfidCardsController(IRfidCardService cards) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<RfidCardDto>> List(CancellationToken ct) => cards.ListAsync(User.GetUserId(), ct);

    [HttpPost]
    [ProducesResponseType<RfidCardDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add(SaveRfidCardRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await cards.AddAsync(User.GetUserId(), request, ct));

    /// <summary>Renames the card, or turns it on or off.</summary>
    [HttpPatch("{id:int}")]
    [ProducesResponseType<RfidCardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<RfidCardDto> Update(int id, UpdateRfidCardRequest request, CancellationToken ct) =>
        cards.UpdateAsync(User.GetUserId(), id, request, ct);

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await cards.DeleteAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}
