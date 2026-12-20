using EVCharge.Api.Infrastructure;
using EVCharge.Core.Accounts;
using EVCharge.Core.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EVCharge.Api.Controllers;

/// <summary>The signed-in user's own account: profile, password, settings.</summary>
[ApiController]
[Route("api/me")]
[Authorize]
[Produces("application/json")]
public sealed class MeController(IAccountService accounts) : ControllerBase
{
    [HttpGet]
    public Task<UserProfile> Get(CancellationToken ct) =>
        accounts.GetProfileAsync(User.GetUserId(), ct);

    [HttpPut]
    [ProducesResponseType<UserProfile>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<UserProfile> Update(UpdateProfileRequest request, CancellationToken ct) =>
        accounts.UpdateProfileAsync(User.GetUserId(), request, ct);

    /// <summary>Changes the password, signs out other devices and returns new tokens for this one.</summary>
    [HttpPost("password")]
    [EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<AuthResponse> ChangePassword(ChangePasswordRequest request, CancellationToken ct) =>
        accounts.ChangePasswordAsync(User.GetUserId(), request, ct);

    /// <summary>Deletes the account for good. Asks for the password again.</summary>
    [HttpDelete]
    [EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(DeleteAccountRequest request, CancellationToken ct)
    {
        await accounts.DeleteAsync(User.GetUserId(), request.Password, ct);
        return NoContent();
    }

    [HttpGet("settings")]
    public Task<UserSettings> GetSettings(CancellationToken ct) =>
        accounts.GetSettingsAsync(User.GetUserId(), ct);

    /// <summary>Changes only the settings that are sent.</summary>
    [HttpPatch("settings")]
    public Task<UserSettings> UpdateSettings(UpdateSettingsRequest request, CancellationToken ct) =>
        accounts.UpdateSettingsAsync(User.GetUserId(), request, ct);
}
