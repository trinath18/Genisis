using FluentValidation;
using Genisis.Api.Common;
using Genisis.Api.Data;

namespace Genisis.Api.Invoice.BillCapture;

/// <summary>One check of a bill against the case and the invoice it makes.</summary>
/// <param name="Name">What is checked.</param>
/// <param name="Ok">Whether it agrees.</param>
/// <param name="Detail">What was found.</param>
public record BillCheck(string Name, bool Ok, string Detail);

/// <summary>An amount the bill and an invoice already saved under the bill's number do not agree on.</summary>
/// <param name="Key">The invoice field.</param>
/// <param name="Label">What the form calls it.</param>
/// <param name="Saved">The saved invoice's amount.</param>
/// <param name="Bill">The bill's amount.</param>
public record BillDifference(string Key, string Label, decimal? Saved, decimal? Bill);

/// <summary>The invoice already saved for the case under the bill's number.</summary>
/// <param name="Index">The invoice's index.</param>
/// <param name="InvoiceNo">Its number.</param>
/// <param name="Amount">Its amount.</param>
/// <param name="InWorksheet">Whether a worksheet has used it (it is then adjusted through Worksheet Adjustment).</param>
/// <param name="WorksheetVersion">The worksheet version that used it.</param>
/// <param name="Bordxed">Whether it has been bordxed (it cannot change).</param>
public record BillExistingInvoice(int Index, string? InvoiceNo, decimal? Amount, bool InWorksheet, string? WorksheetVersion, bool Bordxed);

/// <summary>The invoice the bill makes: what the form is filled with for the user to confirm.</summary>
/// <param name="InvoiceNo">The bill number.</param>
/// <param name="InvoiceDate">The bill date.</param>
/// <param name="PayTo">H: the hospital is paid.</param>
/// <param name="Payee">The case's hospital.</param>
/// <param name="Amounts">The amounts by field.</param>
/// <param name="InvoiceAmount">The invoice amount these make (the form's arithmetic).</param>
public record BillProposedInvoice(string? InvoiceNo, DateTime? InvoiceDate, string PayTo, string? Payee, Dictionary<string, decimal?> Amounts, decimal InvoiceAmount);

/// <summary>A read bill set against its case: the reading, the checks, the invoice it makes and the one it would change.</summary>
public record BillReview(BillCaptureRow Capture, BillTemplateRow Template, BillReading Reading, List<BillCheck> Checks, BillProposedInvoice Proposed, BillExistingInvoice? Existing,
    List<BillDifference> Differences);

/// <summary>The invoice saved from a bill.</summary>
public class BillCaptureInvoiceRequest
{
    /// <summary>The case.</summary>
    public string? CaseNo { get; set; }

    /// <summary>The invoice's index.</summary>
    public int? InvoiceIndex { get; set; }
}

/// <summary>The case and the invoice index are needed.</summary>
public sealed class BillCaptureInvoiceRequestValidator : RequestValidator<BillCaptureInvoiceRequest>
{
    /// <summary>Declares the rules.</summary>
    public BillCaptureInvoiceRequestValidator()
    {
        RuleFor((r) => r.CaseNo).Must((v) => !string.IsNullOrWhiteSpace(v)).WithMessage("Please enter Case Number!");
        RuleFor((r) => r.InvoiceIndex).NotNull().WithMessage("Please select the invoice.");
    }
}

/// <summary>Invoice Processing > Upload Bill: stores a hospital bill for the reader, and sets what it read against the case.</summary>
public class BillCaptureService(IDbSessions sessions, IBillCaptureRepository captures, IBillTemplateRepository templates, InvoiceService invoices, InvoiceEntryService entry,
    IBillReadingSignal signal, TimeProvider clock, ILogger<BillCaptureService> log)
{
    /// <summary>The largest file taken.</summary>
    public const long MaxUploadBytes = 25 * 1024 * 1024;

    /// <summary>The kinds of file taken.</summary>
    public static readonly string[] Extensions = [".pdf", ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".bmp"];

    /// <summary>The file, checked: its name and bytes.</summary>
    public static async Task<(string Name, byte[] Data)> FileAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("Please choose the bill to upload.");
        if (file.Length > MaxUploadBytes) throw new BusinessRuleException("The file is larger than 25 MB.");
        var name = Path.GetFileName(file.FileName ?? "").Trim();
        if (name.Length == 0 || !Extensions.Contains(Path.GetExtension(name).ToLowerInvariant()))
            throw new BusinessRuleException("The bill must be a PDF or an image (JPG, PNG, TIFF or BMP).");
        if (name.Length > 200) name = name[^200..];
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        return (name, stream.ToArray());
    }

    /// <summary>Stores a bill of the case to be read with the case hospital's template.</summary>
    public async Task<BillCaptureRow> UploadAsync(string caseNo, IFormFile? file, string userCode)
    {
        var (name, data) = await FileAsync(file);
        var header = (await invoices.GetCaseAsync(caseNo)).Header;
        await using var session = await sessions.BeginAsync();
        var template = await templates.ForHospitalAsync(session, header.HospitalCode ?? "")
            ?? throw new BusinessRuleException($"There is no bill template for {header.Hospital ?? header.HospitalCode ?? "the case's hospital"}. Add one under Maintenance > Bill Templates.");
        // Picking a sample saves a new template before its rules are typed: a bill read with it would come back with nothing found.
        if (BillRules.FromJson(template.Rules).Missing() is { Count: > 0 } missing)
            throw new BusinessRuleException($"The bill template \"{template.Name}\" is not finished: it still needs {string.Join(", ", missing)}. Complete it under Maintenance > Bill Templates, then upload the bill.");
        var id = await captures.AddAsync(session, "B", header.CaseNo, template.TemplateId, name, data, userCode, clock.GetLocalNow().DateTime);
        var row = await captures.GetAsync(session, id) ?? throw new NotFoundException("Record not found!");
        await session.CommitAsync();
        signal.Notify();
        log.LogInformation("Bill {File} uploaded for case {CaseNumber} by {User} (capture {CaptureId}, template {TemplateId})", name, header.CaseNo, userCode, id, template.TemplateId);
        return row;
    }

    /// <summary>A bill's state.</summary>
    public async Task<BillCaptureRow> GetAsync(int captureId)
    {
        await using var session = await sessions.OpenAsync();
        return await captures.GetAsync(session, captureId) is { Kind: "B" } row ? row : throw new NotFoundException("Record not found!");
    }

    /// <summary>The bills uploaded for a case.</summary>
    public async Task<List<BillCaptureRow>> ListAsync(string caseNo)
    {
        await using var session = await sessions.OpenAsync();
        return await captures.ListForCaseAsync(session, caseNo.Trim());
    }

    /// <summary>The bill read with its template and set against the case and its invoices.</summary>
    public async Task<BillReview> ReviewAsync(int captureId)
    {
        BillCaptureRow capture;
        BillTemplateRow template;
        await using (var session = await sessions.OpenAsync())
        {
            capture = await captures.GetAsync(session, captureId) is { Kind: "B" } row ? row : throw new NotFoundException("Record not found!");
            if (capture.Status != "D")
                throw new BusinessRuleException(capture.Status == "F" ? capture.Error ?? "The bill could not be read." : "The bill has not been read yet.");
            template = (capture.TemplateId is { } id ? await templates.GetAsync(session, id) : null)
                ?? throw new BusinessRuleException("The template the bill was read with has been removed. Upload the bill again.");
        }
        var document = BillReadingWorker.Document(capture.Ocr) ?? new OcrDocument(0, []);
        var reading = BillReader.Read(document, BillRules.FromJson(template.Rules));
        var caseResult = await invoices.GetCaseAsync(capture.CaseNo ?? "");
        var header = caseResult.Header;

        var amounts = reading.Amounts.ToDictionary((a) => a.Key, (a) => (decimal?)a.Value);
        var calculation = InvoiceCalculator.Calculate(amounts, "H", 0m, false);
        var proposed = new BillProposedInvoice(reading.Header.BillNo, reading.Header.BillDate, "H", header.HospitalCode, amounts, calculation.InvoiceAmount);

        BillExistingInvoice? existing = null;
        var differences = new List<BillDifference>();
        var billKey = BillReader.Key(reading.Header.BillNo);
        if (billKey.Length > 0 && caseResult.Invoices.FirstOrDefault((i) => BillReader.Key(i.InvoiceNo) == billKey) is { } saved)
        {
            var form = await entry.FormAsync(header.CaseNo, saved.Index);
            existing = new BillExistingInvoice(saved.Index, saved.InvoiceNo, saved.Amount, form.InWorksheet, saved.WorksheetVersion, form.Bordxed);
            foreach (var field in BillReader.Targets)
            {
                var was = form.Form.Amounts.GetValueOrDefault(field.Key);
                var now = amounts.GetValueOrDefault(field.Key);
                if ((was ?? 0m) != (now ?? 0m)) differences.Add(new BillDifference(field.Key, $"{field.Section}: {field.Label}", was, now));
            }
        }
        return new BillReview(capture, template, reading, Checks(reading, header, template, calculation.InvoiceAmount, existing), proposed, existing, differences);
    }

    /// <summary>The checks of a bill against its case.</summary>
    public static List<BillCheck> Checks(BillReading reading, InvoiceCaseHeader header, BillTemplateRow template, decimal invoiceAmount, BillExistingInvoice? existing)
    {
        static string D(DateTime? d) => d?.ToString("dd/MM/yyyy") ?? "not found";
        var h = reading.Header;
        var total = h.GrandTotal;
        var checks = new List<BillCheck>
        {
            new("Bill number", h.BillNo is not null, h.BillNo ?? "not found"),
            new("Case", h.CaseNo == header.CaseNo,
                h.CaseNo is null ? $"The GL reference was not found or has no case number ({h.GlRef ?? "nothing read"})." : h.CaseNo == header.CaseNo ? $"GL reference {h.GlRef} is for case {h.CaseNo}." : $"GL reference {h.GlRef} is for case {h.CaseNo}, not {header.CaseNo}."),
            new("Hospital", string.Equals(template.HospitalCode, header.HospitalCode, StringComparison.OrdinalIgnoreCase),
                $"Read with the template of {template.HospitalName ?? template.HospitalCode}; the case's hospital is {header.Hospital ?? header.HospitalCode ?? "not set"}."),
            new("Admission date", h.Admitted is not null && h.Admitted?.Date == header.Admitted?.Date, $"Bill {D(h.Admitted)}, case {D(header.Admitted)}."),
            new("Discharge date", h.Discharged is not null && h.Discharged?.Date == header.Discharged?.Date, $"Bill {D(h.Discharged)}, case {D(header.Discharged)}."),
            new("Lines add up to the bill's total", total is not null && Math.Abs(reading.LinesTotal - total.Value) <= 0.005m,
                total is null ? "The bill's total was not found." : $"Lines used {reading.LinesTotal:N2}, bill total {total:N2}."),
            new("Invoice amount equals the bill's total", total is not null && invoiceAmount == total.Value,
                total is null ? $"Invoice amount {invoiceAmount:N2}; the bill's total was not found." : $"Invoice amount {invoiceAmount:N2}, bill total {total:N2}."),
            new("Line amounts agree", reading.Lines.All((l) => l.Field is null || l.Problem is null),
                reading.Lines.Count((l) => l.Field is not null && l.Problem is not null) is var bad and > 0 ? $"{bad} line(s) where gross less discount plus tax is not the amount." : "Every line used agrees."),
        };
        checks.Add(existing is null
            ? new BillCheck("Invoice", true, "No invoice of the case has this number: a new invoice will be added.")
            : new BillCheck("Invoice", !existing.Bordxed,
                existing.Bordxed ? $"Invoice {existing.InvoiceNo} has been bordxed and cannot change."
                : existing.InWorksheet ? $"Invoice {existing.InvoiceNo} is in worksheet version {existing.WorksheetVersion}: adjust that worksheet."
                : $"Invoice {existing.InvoiceNo} is already saved ({existing.Amount:N2}): it will be changed."));
        return checks;
    }

    /// <summary>Removes a bill uploaded by mistake, with its file and what was read.</summary>
    public async Task DeleteAsync(int captureId, string userCode)
    {
        await using var session = await sessions.BeginAsync();
        var result = await captures.DeleteAsync(session, captureId);
        if (result == 1) throw new NotFoundException("Record not found!");
        if (result == 2) throw new BusinessRuleException("This bill cannot be deleted: an invoice was saved from it. Remove the invoice first.");
        await session.CommitAsync();
        log.LogInformation("Bill capture {CaptureId} removed by {User}", captureId, userCode);
    }

    /// <summary>Marks the invoice saved from the bill.</summary>
    public async Task SetInvoiceAsync(int captureId, BillCaptureInvoiceRequest request)
    {
        await using var session = await sessions.BeginAsync();
        if (await captures.SetInvoiceAsync(session, captureId, request.CaseNo!.Trim(), request.InvoiceIndex!.Value) != 0) throw new NotFoundException("Record not found!");
        await session.CommitAsync();
    }
}
