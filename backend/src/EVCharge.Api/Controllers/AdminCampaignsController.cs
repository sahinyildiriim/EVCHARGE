using EVCharge.Core.Auth;
using EVCharge.Core.Campaigns;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>Campaign management, for the admin panel to come.</summary>
[ApiController]
[Route("api/admin/campaigns")]
[Authorize(Roles = Roles.Admin)]
[Produces("application/json")]
public sealed class AdminCampaignsController(IAdminCampaignService campaigns) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AdminCampaignDto>> List(CancellationToken ct) => campaigns.ListAsync(ct);

    [HttpPost]
    [ProducesResponseType<AdminCampaignDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(SaveCampaignRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await campaigns.CreateAsync(request, ct));

    /// <summary>Changes everything but the code; set isActive false to switch it off.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminCampaignDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminCampaignDto> Update(int id, SaveCampaignRequest request, CancellationToken ct) =>
        campaigns.UpdateAsync(id, request, ct);
}
