using EVCharge.Core.Auth;
using EVCharge.Core.Stations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Controllers;

/// <summary>Platform admin tools for station data.</summary>
[ApiController]
[Route("api/admin/stations")]
[Authorize(Roles = Roles.Admin)]
[Produces("application/json")]
public sealed class AdminStationsController(IStationImporter importer) : ControllerBase
{
    /// <summary>
    /// Imports Istanbul's charge points from Open Charge Map: adds new ones, updates changed ones,
    /// deactivates removed ones. Safe to run again.
    /// </summary>
    [HttpPost("import/open-charge-map")]
    [ProducesResponseType<StationImportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<StationImportResult> ImportOpenChargeMap(CancellationToken ct) => importer.ImportAsync(ct);
}
