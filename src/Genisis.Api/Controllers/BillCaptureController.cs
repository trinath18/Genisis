using Genisis.Api.Auth;
using Genisis.Api.Common;
using Genisis.Api.Invoice.BillCapture;
using Microsoft.AspNetCore.Mvc;

namespace Genisis.Api.Controllers;

/// <summary>Invoice > Invoice Processing > Upload Bill: a hospital bill read by OCR and checked against the case, to fill the invoice the user confirms (new; the desktop had no bill reading).</summary>
[Route("api/invoice/bill-capture")]
[RequireAccess(AccessRight.InvoiceProcessing)]
public class BillCaptureController(BillCaptureService service) : ApiControllerBase
{
    /// <summary>Uploads a bill of the case to be read.</summary>
    [HttpPost("{cas}")]
    [RequestSizeLimit(BillCaptureService.MaxUploadBytes + 1024 * 1024)]
    public async Task<ActionResult<BillCaptureRow>> Upload(string cas, IFormFile? file) => Ok(await service.UploadAsync(cas, file, UserCode));

    /// <summary>The bills uploaded for a case.</summary>
    [HttpGet("case/{cas}")]
    public async Task<ActionResult<List<BillCaptureRow>>> List(string cas) => Ok(await service.ListAsync(cas));

    /// <summary>A bill's reading state.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<BillCaptureRow>> Get(int id) => Ok(await service.GetAsync(id));

    /// <summary>The read bill set against its case and invoices.</summary>
    [HttpGet("{id:int}/review")]
    public async Task<ActionResult<BillReview>> Review(int id) => Ok(await service.ReviewAsync(id));

    /// <summary>Removes a bill uploaded by mistake (not one an invoice was saved from).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.DeleteAsync(id, UserCode);
        return NoContent();
    }

    /// <summary>Marks the invoice saved from the bill.</summary>
    [HttpPost("{id:int}/invoice")]
    public async Task<IActionResult> Invoice(int id, BillCaptureInvoiceRequest request)
    {
        await service.SetInvoiceAsync(id, request);
        return NoContent();
    }
}
