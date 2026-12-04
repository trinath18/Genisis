using Genisis.Api.Auth;
using Genisis.Api.Authorize.ClaimTracking;
using Genisis.Api.Authorize.Dcu;
using Genisis.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace Genisis.Api.Controllers;

/// <summary>Authorize Claims > Claim Tracking > Claim Report 1 to 4 (legacy FrmClaimRpt .. FrmClaimRpt4, and FrmClaimRptNep .. Nep4 pointed at the Jupiter server).</summary>
[Route("api/authorize/claim-tracking")]
[RequireAccess(AccessRight.AuthorizeClaimTracking)]
public class AuthorizeClaimTrackingController(ClaimTrackingService service) : ApiControllerBase
{
    /// <summary>ComboListing: a form's report types, selections and fields, and the lists of its panel.</summary>
    [HttpGet("{form:int}/lookups")]
    public async Task<ActionResult<ClaimTrackingLookups>> Lookups(int form) => Ok(await service.LookupsAsync(form));

    /// <summary>cboPayorCode_Click: the group companies of a payor.</summary>
    [HttpGet("group-companies")]
    public async Task<ActionResult<List<string>>> GroupCompanies([FromQuery] string? payor) => Ok(await service.GroupCompaniesAsync(payor));

    /// <summary>cmdSearch_Click: the list asked for.</summary>
    [HttpPost("{form:int}/run")]
    public async Task<ActionResult<DcuReportResult>> Run(int form, ClaimTrackingRequest request) => Ok(await service.RunAsync(form, request, UserCode));
}
