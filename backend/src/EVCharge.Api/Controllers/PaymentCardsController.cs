using EVCharge.Api.Infrastructure;
using EVCharge.Core.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>The driver's saved cards. Only the brand, last four digits and expiry come back.</summary>
[ApiController]
[Route("api/payment-cards")]
[Authorize]
[Produces("application/json")]
public sealed class PaymentCardsController(IPaymentCardService cards) : ControllerBase
{
    /// <summary>The cards, the default one first.</summary>
    [HttpGet]
    public Task<IReadOnlyList<PaymentCardDto>> List(CancellationToken ct) => cards.ListAsync(User.GetUserId(), ct);

    /// <summary>Saves a card. The number and CVC go to the payment provider and are not stored.</summary>
    [HttpPost]
    [ProducesResponseType<PaymentCardDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add(AddCardRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await cards.AddAsync(User.GetUserId(), request, ct));

    /// <summary>Removes a card. If it was the default, the oldest remaining one takes over.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await cards.DeleteAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/default")]
    [ProducesResponseType<PaymentCardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PaymentCardDto> SetDefault(int id, CancellationToken ct) => cards.SetDefaultAsync(User.GetUserId(), id, ct);
}
