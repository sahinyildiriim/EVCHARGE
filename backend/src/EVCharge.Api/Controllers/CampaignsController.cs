using EVCharge.Api.Infrastructure;
using EVCharge.Core.Campaigns;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>Discount codes. An added code applies by itself to the next charge that fits it.</summary>
[ApiController]
[Route("api/campaigns")]
[Authorize]
[Produces("application/json")]
public sealed class CampaignsController(ICampaignService campaigns) : ControllerBase
{
    /// <summary>The driver's waiting codes, then codes that can be added, then used ones.</summary>
    [HttpGet]
    public Task<IReadOnlyList<CampaignDto>> List(CancellationToken ct) => campaigns.ListAsync(User.GetUserId(), ct);

    /// <summary>Adds a code to the account ("Kullan").</summary>
    [HttpPost("redeem")]
    [ProducesResponseType<CampaignDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<CampaignDto> Redeem(RedeemCampaignRequest request, CancellationToken ct) =>
        campaigns.RedeemAsync(User.GetUserId(), request.Code, ct);
}
