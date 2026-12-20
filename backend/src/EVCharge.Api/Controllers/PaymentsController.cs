using EVCharge.Api.Infrastructure;
using EVCharge.Core.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>The driver's payment history: reservation fees, refunds and charging.</summary>
[ApiController]
[Route("api/payments")]
[Authorize]
[Produces("application/json")]
public sealed class PaymentsController(IPaymentHistoryService history) : ControllerBase
{
    /// <summary>Newest first.</summary>
    [HttpGet]
    public Task<IReadOnlyList<PaymentDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        history.ListAsync(User.GetUserId(), page, pageSize, ct);
}
