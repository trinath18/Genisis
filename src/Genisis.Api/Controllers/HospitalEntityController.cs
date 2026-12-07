using Genisis.Api.Auth;
using Genisis.Api.Common;
using Genisis.Api.Maintenance.Hospitals;
using Microsoft.AspNetCore.Mvc;

namespace Genisis.Api.Controllers;

/// <summary>Maintenance > Entity > Hospital: the hospitals (dbo.HOS), searched, added and changed. A hospital is named by its name (the table's key) in
/// the query string, as its code is not unique in the existing data.</summary>
[Route("api/maintenance/entity/hospitals")]
[RequireAccess(AccessRight.EntityMaintenance)]
public class HospitalEntityController(HospitalService service) : ApiControllerBase
{
    /// <summary>The hospital groups and the states to suggest.</summary>
    [HttpGet("lookups")]
    public async Task<ActionResult<HospitalLookups>> Lookups() => Ok(await service.GetLookupsAsync());

    /// <summary>The hospitals whose code or name holds the text, of one status when given.</summary>
    [HttpGet]
    public async Task<ActionResult<List<HospitalListItem>>> Search([FromQuery] HospitalSearch search) => Ok(await service.SearchAsync(search));

    /// <summary>One hospital's details.</summary>
    [HttpGet("detail")]
    public async Task<ActionResult<Hospital>> Get([FromQuery] string name) => Ok(await service.GetAsync(name ?? ""));

    /// <summary>Adds a hospital.</summary>
    [HttpPost]
    public async Task<IActionResult> Add(Hospital hospital) => Ok(new { hospital = await service.SaveAsync(null, hospital, UserCode), message = "Hospital added." });

    /// <summary>Changes the hospital named <paramref name="name"/> (its code stays as saved).</summary>
    [HttpPut]
    public async Task<IActionResult> Change([FromQuery] string name, Hospital hospital) => Ok(new { hospital = await service.SaveAsync(name, hospital, UserCode), message = "Hospital saved." });
}
