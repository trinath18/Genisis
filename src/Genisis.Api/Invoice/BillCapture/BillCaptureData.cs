using System.Text.Json.Serialization;
using Genisis.Api.Data;

namespace Genisis.Api.Invoice.BillCapture;

/// <summary>A hospital a template can be for.</summary>
public record BillHospital(string Code, string? Name);

/// <summary>A template (<c>genisis.BillTemplate</c>) with the state of its sample.</summary>
public class BillTemplateRow
{
    /// <summary>Id.</summary>
    public int TemplateId { get; set; }

    /// <summary>Hospital code (HOS).</summary>
    public string HospitalCode { get; set; } = "";

    /// <summary>Hospital name.</summary>
    public string? HospitalName { get; set; }

    /// <summary>What the template is called.</summary>
    public string Name { get; set; } = "";

    /// <summary>Whether the hospital's bills are read with it.</summary>
    public bool Active { get; set; }

    /// <summary>The rules as stored (JSON); sent as <see cref="BillRules"/>.</summary>
    [JsonIgnore]
    public string? Rules { get; set; }

    /// <summary>The sample bill.</summary>
    public int? SampleCaptureId { get; set; }

    /// <summary>The sample's file name.</summary>
    public string? SampleName { get; set; }

    /// <summary>The sample's reading state (Q, R, D, F).</summary>
    public string? SampleStatus { get; set; }

    /// <summary>Who changed it last.</summary>
    public string? LastUpdateUser { get; set; }

    /// <summary>When.</summary>
    public DateTime? LastUpdateDate { get; set; }
}

/// <summary>A bill or a sample stored to be read (<c>genisis.BillCapture</c>), without its file.</summary>
public class BillCaptureRow
{
    /// <summary>Id.</summary>
    public int CaptureId { get; set; }

    /// <summary>B a bill for a case, S a template's sample.</summary>
    public string Kind { get; set; } = "";

    /// <summary>The case (a bill).</summary>
    public string? CaseNo { get; set; }

    /// <summary>The template it is read with.</summary>
    public int? TemplateId { get; set; }

    /// <summary>The file's name.</summary>
    public string FileName { get; set; } = "";

    /// <summary>Q waiting, R being read, D read, F failed.</summary>
    public string Status { get; set; } = "";

    /// <summary>Pages in the file, once known.</summary>
    public int? PageCount { get; set; }

    /// <summary>Pages looked at so far.</summary>
    public int PagesRead { get; set; }

    /// <summary>Why the reading failed.</summary>
    public string? Error { get; set; }

    /// <summary>The OCR text (JSON <see cref="OcrDocument"/>); not sent.</summary>
    [JsonIgnore]
    public string? Ocr { get; set; }

    /// <summary>The invoice saved from the bill.</summary>
    public int? InvoiceIndex { get; set; }

    /// <summary>Uploaded by.</summary>
    public string? CreatedBy { get; set; }

    /// <summary>Uploaded at.</summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>Read at.</summary>
    public DateTime? ReadDate { get; set; }
}

/// <summary>A capture taken to be read, with its file and its template's rules.</summary>
public class ClaimedCapture
{
    /// <summary>Id.</summary>
    public int CaptureId { get; set; }

    /// <summary>B or S.</summary>
    public string Kind { get; set; } = "";

    /// <summary>File name.</summary>
    public string FileName { get; set; } = "";

    /// <summary>The file.</summary>
    public byte[] FileData { get; set; } = [];

    /// <summary>The template's rules (JSON).</summary>
    public string? Rules { get; set; }
}

/// <summary>The templates and the hospitals they are for.</summary>
public interface IBillTemplateRepository
{
    /// <summary>Every hospital.</summary>
    Task<List<BillHospital>> HospitalsAsync(IDbSession session);

    /// <summary>The templates of a hospital, or all.</summary>
    Task<List<BillTemplateRow>> ListAsync(IDbSession session, string? hospitalCode);

    /// <summary>One template.</summary>
    Task<BillTemplateRow?> GetAsync(IDbSession session, int templateId);

    /// <summary>The template a hospital's bills are read with.</summary>
    Task<BillTemplateRow?> ForHospitalAsync(IDbSession session, string hospitalCode);

    /// <summary>Adds or changes a template: its id; -1 no such hospital, -2 no such template.</summary>
    Task<int> SaveAsync(IDbSession session, int? templateId, string hospitalCode, string name, bool active, string rules, string userCode, DateTime now);

    /// <summary>Removes a template and its sample: 0 removed, 1 not found.</summary>
    Task<int> DeleteAsync(IDbSession session, int templateId);
}

/// <summary>The bills and samples to read, and what was read.</summary>
public interface IBillCaptureRepository
{
    /// <summary>Stores a file to be read: its id; -2 no such template.</summary>
    Task<int> AddAsync(IDbSession session, string kind, string? caseNo, int? templateId, string fileName, byte[] data, string userCode, DateTime now);

    /// <summary>One capture, with its OCR text.</summary>
    Task<BillCaptureRow?> GetAsync(IDbSession session, int captureId);

    /// <summary>The bills uploaded for a case, the latest first.</summary>
    Task<List<BillCaptureRow>> ListForCaseAsync(IDbSession session, string caseNo);

    /// <summary>Takes the oldest waiting capture to be read.</summary>
    Task<ClaimedCapture?> ClaimAsync(IDbSession session);

    /// <summary>Pages found and read so far.</summary>
    Task ProgressAsync(IDbSession session, int captureId, int pageCount, int pagesRead);

    /// <summary>The end of a reading.</summary>
    Task FinishAsync(IDbSession session, int captureId, string status, string? error, string? ocr, DateTime now);

    /// <summary>Captures left being read are queued again.</summary>
    Task ResetRunningAsync(IDbSession session);

    /// <summary>Queues a capture to be read again: 0 queued, 1 not found or being read.</summary>
    Task<int> RequeueAsync(IDbSession session, int captureId);

    /// <summary>Marks the invoice saved from a bill: 0 done, 1 not found.</summary>
    Task<int> SetInvoiceAsync(IDbSession session, int captureId, string caseNo, int invoiceIndex);

    /// <summary>Removes an uploaded bill: 0 removed, 1 not found, 2 an invoice was saved from it.</summary>
    Task<int> DeleteAsync(IDbSession session, int captureId);
}

/// <inheritdoc />
public sealed class BillTemplateRepository : IBillTemplateRepository
{
    /// <inheritdoc />
    public Task<List<BillHospital>> HospitalsAsync(IDbSession session) => session.Connection.ProcQueryAsync<BillHospital>("genisis.BillTemplate_Hospitals", null, session.Transaction);

    /// <inheritdoc />
    public Task<List<BillTemplateRow>> ListAsync(IDbSession session, string? hospitalCode) =>
        session.Connection.ProcQueryAsync<BillTemplateRow>("genisis.BillTemplate_List", new { hos = hospitalCode }, session.Transaction);

    /// <inheritdoc />
    public Task<BillTemplateRow?> GetAsync(IDbSession session, int templateId) =>
        session.Connection.ProcFirstOrDefaultAsync<BillTemplateRow>("genisis.BillTemplate_Get", new { id = templateId }, session.Transaction);

    /// <inheritdoc />
    public Task<BillTemplateRow?> ForHospitalAsync(IDbSession session, string hospitalCode) =>
        session.Connection.ProcFirstOrDefaultAsync<BillTemplateRow>("genisis.BillTemplate_ForHospital", new { hos = hospitalCode }, session.Transaction);

    /// <inheritdoc />
    public Task<int> SaveAsync(IDbSession session, int? templateId, string hospitalCode, string name, bool active, string rules, string userCode, DateTime now) =>
        session.Connection.ProcSingleAsync<int>("genisis.BillTemplate_Save", new { id = templateId, hos = hospitalCode, name, active, rules, userCode, now }, session.Transaction);

    /// <inheritdoc />
    public Task<int> DeleteAsync(IDbSession session, int templateId) =>
        session.Connection.ProcSingleAsync<int>("genisis.BillTemplate_Delete", new { id = templateId }, session.Transaction);
}

/// <inheritdoc />
public sealed class BillCaptureRepository : IBillCaptureRepository
{
    /// <inheritdoc />
    public Task<int> AddAsync(IDbSession session, string kind, string? caseNo, int? templateId, string fileName, byte[] data, string userCode, DateTime now) =>
        session.Connection.ProcSingleAsync<int>("genisis.BillCapture_Add", new { kind, cas = caseNo, templateId, fileName, data, userCode, now }, session.Transaction);

    /// <inheritdoc />
    public Task<BillCaptureRow?> GetAsync(IDbSession session, int captureId) =>
        session.Connection.ProcFirstOrDefaultAsync<BillCaptureRow>("genisis.BillCapture_Get", new { id = captureId }, session.Transaction);

    /// <inheritdoc />
    public Task<List<BillCaptureRow>> ListForCaseAsync(IDbSession session, string caseNo) =>
        session.Connection.ProcQueryAsync<BillCaptureRow>("genisis.BillCapture_ListForCase", new { cas = caseNo }, session.Transaction);

    /// <inheritdoc />
    public Task<ClaimedCapture?> ClaimAsync(IDbSession session) =>
        session.Connection.ProcFirstOrDefaultAsync<ClaimedCapture>("genisis.BillCapture_Claim", null, session.Transaction);

    /// <inheritdoc />
    public Task ProgressAsync(IDbSession session, int captureId, int pageCount, int pagesRead) =>
        session.Connection.ProcExecAsync("genisis.BillCapture_Progress", new { id = captureId, pageCount, pagesRead }, session.Transaction);

    /// <inheritdoc />
    public Task FinishAsync(IDbSession session, int captureId, string status, string? error, string? ocr, DateTime now) =>
        session.Connection.ProcExecAsync("genisis.BillCapture_Finish", new { id = captureId, status, error, ocr, now }, session.Transaction);

    /// <inheritdoc />
    public Task ResetRunningAsync(IDbSession session) => session.Connection.ProcExecAsync("genisis.BillCapture_ResetRunning", null, session.Transaction);

    /// <inheritdoc />
    public Task<int> RequeueAsync(IDbSession session, int captureId) =>
        session.Connection.ProcSingleAsync<int>("genisis.BillCapture_Requeue", new { id = captureId }, session.Transaction);

    /// <inheritdoc />
    public Task<int> SetInvoiceAsync(IDbSession session, int captureId, string caseNo, int invoiceIndex) =>
        session.Connection.ProcSingleAsync<int>("genisis.BillCapture_SetInvoice", new { id = captureId, cas = caseNo, invoiceIndex }, session.Transaction);

    /// <inheritdoc />
    public Task<int> DeleteAsync(IDbSession session, int captureId) =>
        session.Connection.ProcSingleAsync<int>("genisis.BillCapture_Delete", new { id = captureId }, session.Transaction);
}
