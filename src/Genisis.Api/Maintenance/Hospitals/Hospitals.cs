using FluentValidation;
using Genisis.Api.Common;
using Genisis.Api.Data;

namespace Genisis.Api.Maintenance.Hospitals;

/// <summary>A hospital group of the drop-down (dbo.HOSGrp).</summary>
public record HospitalGroup
{
    /// <summary>HOSGrpCode.</summary>
    public string Code { get; set; } = "";

    /// <summary>HOSGrpName.</summary>
    public string Name { get; set; } = "";
}

/// <summary>A state the screen suggests (dbo.tblState).</summary>
public record HospitalState
{
    /// <summary>State name.</summary>
    public string Name { get; set; } = "";
}

/// <summary>The groups and states of the screen's lists.</summary>
public record HospitalLookups(List<HospitalGroup> Groups, List<string> States);

/// <summary>A hospital of the search's list.</summary>
public record HospitalListItem
{
    /// <summary>HOSCode.</summary>
    public string Code { get; set; } = "";

    /// <summary>HOSName, trailing spaces trimmed.</summary>
    public string Name { get; set; } = "";

    /// <summary>HOSName exactly as stored (the table's key, which names the hospital to open or change; a few end in a line break or tab).</summary>
    public string Key { get; set; } = "";

    /// <summary>HOSState.</summary>
    public string? State { get; set; }

    /// <summary>HOSTown.</summary>
    public string? Town { get; set; }

    /// <summary>HOSTelNo.</summary>
    public string? TelNo { get; set; }

    /// <summary>HOSStatus: P private, G government, O overseas.</summary>
    public string? Status { get; set; }

    /// <summary>HOSPanel: Y or N.</summary>
    public string? Panel { get; set; }

    /// <summary>HOSGrpCode.</summary>
    public string? GroupCode { get; set; }
}

/// <summary>A hospital's details: what the screen shows and saves.</summary>
public class Hospital
{
    /// <summary>HOSCode: what the other tables use; fixed once the hospital is saved.</summary>
    public string? Code { get; set; }

    /// <summary>HOSName.</summary>
    public string? Name { get; set; }

    /// <summary>HOSName exactly as stored (read only): the table's key, which names the hospital to change.</summary>
    public string? Key { get; set; }

    /// <summary>HOSAccCode.</summary>
    public string? AccountCode { get; set; }

    /// <summary>HOSGrpCode.</summary>
    public string? GroupCode { get; set; }

    /// <summary>HOSAdd1.</summary>
    public string? Address1 { get; set; }

    /// <summary>HOSAdd2.</summary>
    public string? Address2 { get; set; }

    /// <summary>HOSAdd3.</summary>
    public string? Address3 { get; set; }

    /// <summary>HOSState.</summary>
    public string? State { get; set; }

    /// <summary>HOSTown.</summary>
    public string? Town { get; set; }

    /// <summary>HOSTelNo.</summary>
    public string? TelNo { get; set; }

    /// <summary>HOSFaxNo.</summary>
    public string? FaxNo { get; set; }

    /// <summary>HOSFaxNoDischarge.</summary>
    public string? FaxNoDischarge { get; set; }

    /// <summary>HOSEmail.</summary>
    public string? Email { get; set; }

    /// <summary>HosBillingEmail.</summary>
    public string? BillingEmail { get; set; }

    /// <summary>HOSHomepage.</summary>
    public string? Homepage { get; set; }

    /// <summary>HOSContact.</summary>
    public string? Contact { get; set; }

    /// <summary>HOSDocName.</summary>
    public string? DoctorName { get; set; }

    /// <summary>HOSRemark.</summary>
    public string? Remark { get; set; }

    /// <summary>HOSPayee.</summary>
    public string? Payee { get; set; }

    /// <summary>HOSStatus: P private, G government, O overseas.</summary>
    public string? Status { get; set; }

    /// <summary>HOSPanel: Y or N.</summary>
    public string? Panel { get; set; }

    /// <summary>HOSDiscInd: Y when the hospital gives a discount.</summary>
    public string? Discount { get; set; }

    /// <summary>HOSRoomandBoard.</summary>
    public decimal? RoomAndBoard { get; set; }

    /// <summary>HOSMinDeposit.</summary>
    public decimal? MinDeposit { get; set; }

    /// <summary>HOSGenManager.</summary>
    public string? GeneralManager { get; set; }

    /// <summary>HOSGMTelNo.</summary>
    public string? GeneralManagerTelNo { get; set; }

    /// <summary>HOSAdmin.</summary>
    public string? Administrator { get; set; }

    /// <summary>HOSAdminTelNo.</summary>
    public string? AdministratorTelNo { get; set; }

    /// <summary>HOSAdmission.</summary>
    public string? Admission { get; set; }

    /// <summary>HOSAdmissionTelNo.</summary>
    public string? AdmissionTelNo { get; set; }

    /// <summary>HOSMarketting.</summary>
    public string? Marketing { get; set; }

    /// <summary>HOSMarkettingTelNo.</summary>
    public string? MarketingTelNo { get; set; }

    /// <summary>HOSCreditControl.</summary>
    public string? CreditControl { get; set; }

    /// <summary>HOSCreditControlTelNo.</summary>
    public string? CreditControlTelNo { get; set; }

    /// <summary>Latitude.</summary>
    public string? Latitude { get; set; }

    /// <summary>Longitude.</summary>
    public string? Longitude { get; set; }

    /// <summary>HOSLastUpdateUser (read only).</summary>
    public string? LastUpdateUser { get; set; }

    /// <summary>HOSLastUpdateDate (read only).</summary>
    public DateTime? LastUpdateDate { get; set; }
}

/// <summary>The search: text in the code or name, and a status.</summary>
public class HospitalSearch
{
    /// <summary>Part of the code or name.</summary>
    public string? Text { get; set; }

    /// <summary>P, G or O.</summary>
    public string? Status { get; set; }
}

/// <summary>The save's checks: a code and a name, each field within its column, Status P/G/O, Panel and Discount Y/N, amounts not negative. Emails are not
/// checked for form: some existing hospitals hold "NA" or a web address there, and that must not stop their other details being saved.</summary>
public sealed class HospitalValidator : RequestValidator<Hospital>
{
    /// <summary>The longest text each field's column takes.</summary>
    public static readonly IReadOnlyDictionary<string, (string Label, int Max, Func<Hospital, string?> Value)> Lengths = new Dictionary<string, (string, int, Func<Hospital, string?>)>
    {
        ["code"] = ("Hospital Code", 10, h => h.Code),
        ["name"] = ("Hospital Name", 200, h => h.Name),
        ["accountCode"] = ("Account Code", 20, h => h.AccountCode),
        ["groupCode"] = ("Group", 8, h => h.GroupCode),
        ["address1"] = ("Address 1", 400, h => h.Address1),
        ["address2"] = ("Address 2", 400, h => h.Address2),
        ["address3"] = ("Address 3", 400, h => h.Address3),
        ["state"] = ("State", 100, h => h.State),
        ["town"] = ("Town", 100, h => h.Town),
        ["telNo"] = ("Tel No", 24, h => h.TelNo),
        ["faxNo"] = ("Fax No", 24, h => h.FaxNo),
        ["faxNoDischarge"] = ("Fax No (Discharge)", 24, h => h.FaxNoDischarge),
        ["email"] = ("Email", 200, h => h.Email),
        ["billingEmail"] = ("Billing Email", 200, h => h.BillingEmail),
        ["homepage"] = ("Homepage", 200, h => h.Homepage),
        ["contact"] = ("Contact Person", 400, h => h.Contact),
        ["doctorName"] = ("Doctor", 400, h => h.DoctorName),
        ["remark"] = ("Remark", 400, h => h.Remark),
        ["payee"] = ("Payee", 200, h => h.Payee),
        ["generalManager"] = ("General Manager", 100, h => h.GeneralManager),
        ["generalManagerTelNo"] = ("General Manager Tel No", 24, h => h.GeneralManagerTelNo),
        ["administrator"] = ("Administrator", 100, h => h.Administrator),
        ["administratorTelNo"] = ("Administrator Tel No", 24, h => h.AdministratorTelNo),
        ["admission"] = ("Admission", 100, h => h.Admission),
        ["admissionTelNo"] = ("Admission Tel No", 24, h => h.AdmissionTelNo),
        ["marketing"] = ("Marketing", 100, h => h.Marketing),
        ["marketingTelNo"] = ("Marketing Tel No", 24, h => h.MarketingTelNo),
        ["creditControl"] = ("Credit Control", 100, h => h.CreditControl),
        ["creditControlTelNo"] = ("Credit Control Tel No", 24, h => h.CreditControlTelNo),
        ["latitude"] = ("Latitude", 100, h => h.Latitude),
        ["longitude"] = ("Longitude", 100, h => h.Longitude),
    };

    /// <summary>Declares the rules.</summary>
    public HospitalValidator()
    {
        RuleFor(h => h.Code).Must(c => !string.IsNullOrWhiteSpace(c)).WithMessage("Please Enter Hospital Code!");
        RuleFor(h => h.Code).Must(c => (c ?? "").Trim().All(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_')).WithMessage("Hospital Code can have only letters, digits, - and _.");
        RuleFor(h => h.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Please Enter Hospital Name!");
        foreach (var (key, (label, max, value)) in Lengths)
            RuleFor(h => value(h)).Must(v => (v ?? "").Trim().Length <= max).OverridePropertyName(key).WithMessage($"{label} can have at most {max} characters.");
        RuleFor(h => h.Status).Must(s => string.IsNullOrWhiteSpace(s) || s.Trim().ToUpperInvariant() is "P" or "G" or "O").WithMessage("Status must be Private, Government or Overseas.");
        RuleFor(h => h.Panel).Must(YesNo).WithMessage("Panel must be Y or N.");
        RuleFor(h => h.Discount).Must(YesNo).WithMessage("Discount must be Y or N.");
        RuleFor(h => h.RoomAndBoard).Must(a => a is null or >= 0).WithMessage("Room and Board cannot be negative.");
        RuleFor(h => h.MinDeposit).Must(a => a is null or >= 0).WithMessage("Minimum Deposit cannot be negative.");
    }

    private static bool YesNo(string? v) => string.IsNullOrWhiteSpace(v) || v.Trim().ToUpperInvariant() is "Y" or "N";
}

/// <summary>Reads and writes dbo.HOS.</summary>
public interface IHospitalRepository
{
    /// <summary>The hospital groups.</summary>
    Task<List<HospitalGroup>> GetGroupsAsync(IDbSession session);

    /// <summary>The states to suggest.</summary>
    Task<List<HospitalState>> GetStatesAsync(IDbSession session);

    /// <summary>The hospitals matching the search.</summary>
    Task<List<HospitalListItem>> SearchAsync(IDbSession session, string? text, string? status);

    /// <summary>One hospital by name, or null.</summary>
    Task<Hospital?> GetAsync(IDbSession session, string name);

    /// <summary>Adds (<paramref name="originalName"/> null) or changes a hospital: 0 saved, -1 code taken, -2 name taken, -3 not found.</summary>
    Task<int> SaveAsync(IDbSession session, string? originalName, Hospital hospital, string userCode);
}

/// <inheritdoc />
public sealed class HospitalRepository : IHospitalRepository
{
    /// <inheritdoc />
    public Task<List<HospitalGroup>> GetGroupsAsync(IDbSession session) => session.Connection.ProcQueryAsync<HospitalGroup>("genisis.Hospital_Groups", null, session.Transaction);

    /// <inheritdoc />
    public Task<List<HospitalState>> GetStatesAsync(IDbSession session) => session.Connection.ProcQueryAsync<HospitalState>("genisis.Hospital_States", null, session.Transaction);

    /// <inheritdoc />
    public Task<List<HospitalListItem>> SearchAsync(IDbSession session, string? text, string? status) =>
        session.Connection.ProcQueryAsync<HospitalListItem>("genisis.Hospital_Search", new { text, status }, session.Transaction);

    /// <inheritdoc />
    public Task<Hospital?> GetAsync(IDbSession session, string name) => session.Connection.ProcFirstOrDefaultAsync<Hospital>("genisis.Hospital_Get", new { name }, session.Transaction);

    /// <inheritdoc />
    public async Task<int> SaveAsync(IDbSession session, string? originalName, Hospital h, string userCode) =>
        await session.Connection.ProcScalarAsync<int>("genisis.Hospital_Save", new
        {
            originalName,
            code = h.Code,
            name = h.Name,
            accountCode = h.AccountCode,
            groupCode = h.GroupCode,
            address1 = h.Address1,
            address2 = h.Address2,
            address3 = h.Address3,
            state = h.State,
            town = h.Town,
            telNo = h.TelNo,
            faxNo = h.FaxNo,
            faxNoDischarge = h.FaxNoDischarge,
            email = h.Email,
            billingEmail = h.BillingEmail,
            homepage = h.Homepage,
            contact = h.Contact,
            doctorName = h.DoctorName,
            remark = h.Remark,
            payee = h.Payee,
            status = h.Status,
            panel = h.Panel,
            discount = h.Discount,
            roomAndBoard = h.RoomAndBoard,
            minDeposit = h.MinDeposit,
            generalManager = h.GeneralManager,
            generalManagerTelNo = h.GeneralManagerTelNo,
            administrator = h.Administrator,
            administratorTelNo = h.AdministratorTelNo,
            admission = h.Admission,
            admissionTelNo = h.AdmissionTelNo,
            marketing = h.Marketing,
            marketingTelNo = h.MarketingTelNo,
            creditControl = h.CreditControl,
            creditControlTelNo = h.CreditControlTelNo,
            latitude = h.Latitude,
            longitude = h.Longitude,
            user = userCode,
        }, session.Transaction);
}

/// <summary>Maintenance > Entity > Hospital: lists, adds and changes the hospitals (dbo.HOS).</summary>
public class HospitalService(IDbSessions sessions, IHospitalRepository repository, ILogger<HospitalService> log)
{
    /// <summary>The groups and states of the screen's lists.</summary>
    public async Task<HospitalLookups> GetLookupsAsync()
    {
        await using var session = await sessions.OpenAsync();
        var groups = await repository.GetGroupsAsync(session);
        var states = await repository.GetStatesAsync(session);
        return new HospitalLookups(groups, states.Select(s => s.Name).ToList());
    }

    /// <summary>The hospitals whose code or name holds the text (LIKE wildcards in it are taken literally), of the status when given.</summary>
    public async Task<List<HospitalListItem>> SearchAsync(HospitalSearch search)
    {
        var text = string.IsNullOrWhiteSpace(search.Text) ? null : Like(search.Text.Trim());
        var status = string.IsNullOrWhiteSpace(search.Status) ? null : search.Status.Trim().ToUpperInvariant()[..1];
        await using var session = await sessions.OpenAsync();
        return await repository.SearchAsync(session, text, status);
    }

    /// <summary>One hospital by name. Throws <see cref="NotFoundException"/> when there is none.</summary>
    public async Task<Hospital> GetAsync(string name)
    {
        await using var session = await sessions.OpenAsync();
        // The name exactly as stored (its key): a few end in a line break or tab, so it is not trimmed.
        return await repository.GetAsync(session, name) ?? throw new NotFoundException($"Hospital {name.Trim()} was not found.");
    }

    /// <summary>Adds a hospital (<paramref name="originalName"/> null) or changes the one with that name (its code is kept); returns the saved hospital.</summary>
    public async Task<Hospital> SaveAsync(string? originalName, Hospital request, string userCode)
    {
        var hospital = Clean(request);
        // The name exactly as stored (its key); the new name is stored trimmed.
        var original = string.IsNullOrWhiteSpace(originalName) ? null : originalName;
        await using var session = await sessions.BeginAsync();
        if (original is not null)
        {
            // The code is what the other tables use: it stays as saved.
            var saved = await repository.GetAsync(session, original) ?? throw new NotFoundException($"Hospital {original.Trim()} was not found. Search again.");
            hospital.Code = saved.Code;
        }
        var result = await repository.SaveAsync(session, original, hospital, userCode);
        if (result == -1) throw new BusinessRuleException($"Hospital Code {hospital.Code} is used by another hospital. Choose another code.");
        if (result == -2) throw new BusinessRuleException($"A hospital named {hospital.Name} is there already.");
        if (result == -3) throw new NotFoundException($"Hospital {original?.Trim()} was not found. Search again.");
        var stored = await repository.GetAsync(session, hospital.Name!) ?? hospital;
        await session.CommitAsync();
        log.LogInformation("Hospital {Code} {Name} {Action} by {User}", hospital.Code, hospital.Name, original is null ? "added" : "changed", userCode);
        return stored;
    }

    /// <summary>The hospital as stored: text trimmed (blank is null), the code, status and the Y/N flags upper case.</summary>
    public static Hospital Clean(Hospital h)
    {
        static string? T(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        static string? U(string? v) => T(v)?.ToUpperInvariant();
        return new Hospital
        {
            Code = U(h.Code),
            Name = T(h.Name),
            AccountCode = T(h.AccountCode),
            GroupCode = T(h.GroupCode),
            Address1 = T(h.Address1),
            Address2 = T(h.Address2),
            Address3 = T(h.Address3),
            State = T(h.State),
            Town = T(h.Town),
            TelNo = T(h.TelNo),
            FaxNo = T(h.FaxNo),
            FaxNoDischarge = T(h.FaxNoDischarge),
            Email = T(h.Email),
            BillingEmail = T(h.BillingEmail),
            Homepage = T(h.Homepage),
            Contact = T(h.Contact),
            DoctorName = T(h.DoctorName),
            Remark = T(h.Remark),
            Payee = T(h.Payee),
            Status = U(h.Status),
            Panel = U(h.Panel),
            Discount = U(h.Discount),
            RoomAndBoard = h.RoomAndBoard,
            MinDeposit = h.MinDeposit,
            GeneralManager = T(h.GeneralManager),
            GeneralManagerTelNo = T(h.GeneralManagerTelNo),
            Administrator = T(h.Administrator),
            AdministratorTelNo = T(h.AdministratorTelNo),
            Admission = T(h.Admission),
            AdmissionTelNo = T(h.AdmissionTelNo),
            Marketing = T(h.Marketing),
            MarketingTelNo = T(h.MarketingTelNo),
            CreditControl = T(h.CreditControl),
            CreditControlTelNo = T(h.CreditControlTelNo),
            Latitude = T(h.Latitude),
            Longitude = T(h.Longitude),
        };
    }

    /// <summary>The search text for LIKE, with its wildcards (and the escape character) taken literally.</summary>
    public static string Like(string text) => text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");
}
