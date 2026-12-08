using Genisis.Api.Auth;
using Genisis.Api.Common;
using Genisis.Api.Maintenance.EntityTables;
using Microsoft.AspNetCore.Mvc;

namespace Genisis.Api.Controllers;

/// <summary>Maintenance > Entity (legacy frmMaintenanceGeneral, "Entity Maintenance"): the Payor Info, Payor Group, Payor Branch, Service Provider,
/// Access Fees, Hospital Group, Group Company, Clinic Info, Agent, Special Approval and Invoice Rec. Mode tabs. A record is named by its key fields in
/// the query string (for example <c>?code=AX</c>, <c>?payor=MA&amp;branch=BIN</c>).</summary>
[Route("api/maintenance/entity/tables")]
[RequireAccess(AccessRight.EntityMaintenance)]
public class EntityTablesController(EntityTableService service) : ApiControllerBase
{
    /// <summary>The tabs: fields (in the desktop's order of checks, with its messages), search criteria, list columns.</summary>
    [HttpGet]
    public ActionResult<EntityTable[]> Tables() => Ok(EntityTableCatalog.Tables);

    /// <summary>The drop-down lists of the tabs.</summary>
    [HttpGet("lookups")]
    public async Task<ActionResult<Dictionary<string, List<EntityLookupOption>>>> Lookups() => Ok(await service.GetLookupsAsync());

    /// <summary>The tab's records matching the criteria in the query string.</summary>
    [HttpGet("{table}")]
    public async Task<ActionResult<EntitySearchResult>> Search(string table) => Ok(await service.SearchAsync(table, Query()));

    /// <summary>One record, by its key fields in the query string.</summary>
    [HttpGet("{table}/detail")]
    public async Task<ActionResult<Dictionary<string, string?>>> Get(string table) => Ok(await service.GetAsync(table, Query()));

    /// <summary>Adds a record.</summary>
    [HttpPost("{table}")]
    public async Task<IActionResult> Add(string table, EntityRecordRequest request) =>
        Ok(new { record = await service.SaveAsync(table, null, request.Values, UserCode), message = "Record Saved..." });

    /// <summary>Changes the record named by the key fields in the query string.</summary>
    [HttpPut("{table}")]
    public async Task<IActionResult> Change(string table, EntityRecordRequest request) =>
        Ok(new { record = await service.SaveAsync(table, Query(), request.Values, UserCode), message = "Record Updated..." });

    /// <summary>Deletes the record named by the key fields in the query string.</summary>
    [HttpDelete("{table}")]
    public async Task<IActionResult> Delete(string table)
    {
        await service.DeleteAsync(table, Query(), UserCode);
        return Ok(new { message = "Record Deleted..." });
    }

    private Dictionary<string, string?> Query() => Request.Query.ToDictionary(q => q.Key, q => (string?)q.Value.ToString());
}
