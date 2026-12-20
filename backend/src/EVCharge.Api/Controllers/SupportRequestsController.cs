using EVCharge.Api.Infrastructure;
using EVCharge.Core.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

[ApiController]
[Route("api/support-requests")]
[Authorize]
[Produces("application/json")]
public sealed class SupportRequestsController(ISupportRequestService support) : ControllerBase
{
    /// <summary>The driver's requests, newest first.</summary>
    [HttpGet]
    public Task<IReadOnlyList<SupportRequestDto>> List(CancellationToken ct) => support.ListAsync(User.GetUserId(), ct);

    /// <summary>Sends a request; a confirmation e-mail with its reference follows.</summary>
    [HttpPost]
    [ProducesResponseType<SupportRequestDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateSupportRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await support.CreateAsync(User.GetUserId(), request, ct));
}
