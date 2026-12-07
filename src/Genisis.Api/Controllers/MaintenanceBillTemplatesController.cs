using Genisis.Api.Auth;
using Genisis.Api.Common;
using Genisis.Api.Invoice.BillCapture;
using Genisis.Api.Maintenance.BillTemplates;
using Microsoft.AspNetCore.Mvc;

namespace Genisis.Api.Controllers;

/// <summary>Maintenance > Bill Templates: how each hospital's bill is read (new; the desktop had no bill reading).</summary>
[Route("api/maintenance/bill-templates")]
[RequireAccess(AccessRight.BillTemplates)]
public class MaintenanceBillTemplatesController(BillTemplateService service) : ApiControllerBase
{
    /// <summary>The hospitals a template can be for.</summary>
    [HttpGet("hospitals")]
    public async Task<ActionResult<List<BillHospital>>> Hospitals() => Ok(await service.HospitalsAsync());

    /// <summary>The invoice fields a bill line can go to.</summary>
    [HttpGet("fields")]
    public ActionResult<List<BillTargetField>> Fields() => Ok(BillTemplateService.Fields());

    /// <summary>The templates, of one hospital or of all.</summary>
    [HttpGet]
    public async Task<ActionResult<List<BillTemplateRow>>> List([FromQuery] string? hospital) => Ok(await service.ListAsync(hospital));

    /// <summary>A template with its rules and sample.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<BillTemplateDetail>> Get(int id) => Ok(await service.GetAsync(id));

    /// <summary>Adds or changes a template.</summary>
    [HttpPost]
    public async Task<IActionResult> Save(BillTemplateRequest request) => Ok(new { templateId = await service.SaveAsync(request, UserCode), message = "Record Saved..." });

    /// <summary>Removes a template and its sample.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.DeleteAsync(id, UserCode);
        return NoContent();
    }

    /// <summary>Uploads the template's sample bill to be read.</summary>
    [HttpPost("{id:int}/sample")]
    [RequestSizeLimit(BillCaptureService.MaxUploadBytes + 1024 * 1024)]
    public async Task<ActionResult<BillCaptureRow>> Sample(int id, IFormFile? file) => Ok(await service.UploadSampleAsync(id, file, UserCode));

    /// <summary>Reads the sample again.</summary>
    [HttpPost("{id:int}/sample/reread")]
    public async Task<ActionResult<BillCaptureRow>> Reread(int id) => Ok(await service.RereadSampleAsync(id));

    /// <summary>Reads the sample with the rules given, without saving them.</summary>
    [HttpPost("test")]
    public async Task<ActionResult<BillReading>> Test(BillTemplateRequest request) => Ok(await service.TestAsync(request));
}
