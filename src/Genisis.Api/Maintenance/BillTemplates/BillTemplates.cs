using FluentValidation;
using Genisis.Api.Common;
using Genisis.Api.Data;
using Genisis.Api.Invoice.BillCapture;

namespace Genisis.Api.Maintenance.BillTemplates;

/// <summary>A template with its rules and the state of its sample.</summary>
/// <param name="Template">The template.</param>
/// <param name="Rules">How the hospital's bill is read.</param>
/// <param name="Sample">The sample bill, once uploaded.</param>
public record BillTemplateDetail(BillTemplateRow Template, BillRules Rules, BillCaptureRow? Sample);

/// <summary>A field a bill line can go to.</summary>
/// <param name="Key">The invoice column.</param>
/// <param name="Label">What the form calls it.</param>
/// <param name="Section">The group of the form it is in.</param>
public record BillTargetField(string Key, string Label, string Section);

/// <summary>A template to save, or to try on its sample.</summary>
public class BillTemplateRequest
{
    /// <summary>The template; none to add one.</summary>
    public int? TemplateId { get; set; }

    /// <summary>Hospital code.</summary>
    public string? HospitalCode { get; set; }

    /// <summary>Name.</summary>
    public string? Name { get; set; }

    /// <summary>Whether the hospital's bills are read with it.</summary>
    public bool Active { get; set; } = true;

    /// <summary>How the bill is read.</summary>
    public BillRules? Rules { get; set; }
}

/// <summary>The template's checks, in the order the form shows them.</summary>
public sealed class BillTemplateRequestValidator : RequestValidator<BillTemplateRequest>
{
    private static readonly HashSet<string> Targets = BillReader.Targets.Select((f) => f.Key).ToHashSet();

    /// <summary>Declares the rules.</summary>
    public BillTemplateRequestValidator()
    {
        RuleFor((r) => r.HospitalCode).Must((v) => !string.IsNullOrWhiteSpace(v)).WithMessage("Please select the hospital.");
        RuleFor((r) => r.Name).Must((v) => !string.IsNullOrWhiteSpace(v)).WithMessage("Please enter the template name.");
        RuleFor((r) => r.Name).MaximumLength(100).WithMessage("The template name is too long.");
        RuleFor((r) => r.Rules).NotNull().WithMessage("Please enter the reading rules.");
        RuleFor((r) => r.Rules!.Columns).Must((c) => c.Count is > 0 and <= 8 && c.All((x) => BillRules.Roles.Contains(x)) && c.Count((x) => x == "net") == 1)
            .WithMessage("The amount columns must each be gross, discount, tax, net or other, with one net column.");
        RuleFor((r) => r.Rules!.PageMarker).MaximumLength(200).WithMessage("The page marker is too long.");
        RuleFor((r) => r.Rules!.Lines).Must((l) => l.Count <= 500).WithMessage("A template has at most 500 line rules.");
        RuleForEach((r) => r.Rules!.Lines).Must((l) => l.Kind is "line" or "section").WithMessage("A rule is for a line or a section.")
            .Must((l) => !string.IsNullOrWhiteSpace(l.Text) && l.Text.Length <= 200).WithMessage("Each rule needs the bill's text (at most 200 characters).")
            .Must((l) => string.IsNullOrWhiteSpace(l.Field) || Targets.Contains(l.Field)).WithMessage((_, l) => $"\"{l.Text}\" goes to a field the invoice does not have.");
    }
}

/// <summary>Maintenance > Bill Templates: how each hospital's bill is read, tried on a sample bill.</summary>
public class BillTemplateService(IDbSessions sessions, IBillTemplateRepository templates, IBillCaptureRepository captures, IBillReadingSignal signal, TimeProvider clock,
    ILogger<BillTemplateService> log)
{
    private const string NotFound = "Record not found!";

    /// <summary>The hospitals.</summary>
    public async Task<List<BillHospital>> HospitalsAsync()
    {
        await using var session = await sessions.OpenAsync();
        return await templates.HospitalsAsync(session);
    }

    /// <summary>The fields a line can go to.</summary>
    public static List<BillTargetField> Fields() => BillReader.Targets.Select((f) => new BillTargetField(f.Key, f.Label, f.Section)).ToList();

    /// <summary>The templates of a hospital, or all.</summary>
    public async Task<List<BillTemplateRow>> ListAsync(string? hospitalCode)
    {
        await using var session = await sessions.OpenAsync();
        return await templates.ListAsync(session, string.IsNullOrWhiteSpace(hospitalCode) ? null : hospitalCode.Trim());
    }

    /// <summary>A template with its rules and sample.</summary>
    public async Task<BillTemplateDetail> GetAsync(int templateId)
    {
        await using var session = await sessions.OpenAsync();
        var template = await templates.GetAsync(session, templateId) ?? throw new NotFoundException(NotFound);
        var sample = template.SampleCaptureId is { } id ? await captures.GetAsync(session, id) : null;
        return new BillTemplateDetail(template, BillRules.FromJson(template.Rules), sample);
    }

    /// <summary>Adds or changes a template: its id.</summary>
    public async Task<int> SaveAsync(BillTemplateRequest request, string userCode)
    {
        await using var session = await sessions.BeginAsync();
        var id = await templates.SaveAsync(session, request.TemplateId, request.HospitalCode!.Trim(), request.Name!.Trim(), request.Active, request.Rules!.ToJson(), userCode,
            clock.GetLocalNow().DateTime);
        if (id == -1) throw new BusinessRuleException("The hospital is not in the hospital list.");
        if (id == -2) throw new NotFoundException(NotFound);
        await session.CommitAsync();
        log.LogInformation("Bill template {TemplateId} of hospital {Hospital} saved by {User}", id, request.HospitalCode, userCode);
        return id;
    }

    /// <summary>Removes a template and its sample.</summary>
    public async Task DeleteAsync(int templateId, string userCode)
    {
        await using var session = await sessions.BeginAsync();
        if (await templates.DeleteAsync(session, templateId) != 0) throw new NotFoundException(NotFound);
        await session.CommitAsync();
        log.LogInformation("Bill template {TemplateId} removed by {User}", templateId, userCode);
    }

    /// <summary>Stores a sample bill of the template to be read.</summary>
    public async Task<BillCaptureRow> UploadSampleAsync(int templateId, IFormFile? file, string userCode)
    {
        var (name, data) = await BillCaptureService.FileAsync(file);
        await using var session = await sessions.BeginAsync();
        var id = await captures.AddAsync(session, "S", null, templateId, name, data, userCode, clock.GetLocalNow().DateTime);
        if (id == -2) throw new NotFoundException(NotFound);
        var row = await captures.GetAsync(session, id) ?? throw new NotFoundException(NotFound);
        await session.CommitAsync();
        signal.Notify();
        log.LogInformation("Sample {File} uploaded for bill template {TemplateId} by {User}", name, templateId, userCode);
        return row;
    }

    /// <summary>Reads the template's sample again (after its page marker changed; save the template first).</summary>
    public async Task<BillCaptureRow> RereadSampleAsync(int templateId)
    {
        await using var session = await sessions.BeginAsync();
        var template = await templates.GetAsync(session, templateId) ?? throw new NotFoundException(NotFound);
        if (template.SampleCaptureId is not { } id) throw new BusinessRuleException("Upload a sample bill first.");
        if (await captures.RequeueAsync(session, id) != 0) throw new BusinessRuleException("The sample is being read now.");
        var row = await captures.GetAsync(session, id) ?? throw new NotFoundException(NotFound);
        await session.CommitAsync();
        signal.Notify();
        return row;
    }

    /// <summary>Reads the template's sample with the rules given (saved or not): what an uploaded bill would give.</summary>
    public async Task<BillReading> TestAsync(BillTemplateRequest request)
    {
        if (request.TemplateId is not { } templateId) throw new BusinessRuleException("Save the template and upload a sample bill first.");
        await using var session = await sessions.OpenAsync();
        var template = await templates.GetAsync(session, templateId) ?? throw new NotFoundException(NotFound);
        var sample = template.SampleCaptureId is { } id ? await captures.GetAsync(session, id) : null;
        if (sample is null) throw new BusinessRuleException("Upload a sample bill first.");
        if (sample.Status == "F") throw new BusinessRuleException(sample.Error ?? "The sample could not be read.");
        if (sample.Status != "D") throw new BusinessRuleException("The sample has not been read yet.");
        return BillReader.Read(BillReadingWorker.Document(sample.Ocr) ?? new OcrDocument(0, []), request.Rules!);
    }
}
