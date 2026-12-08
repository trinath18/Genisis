namespace Genisis.Api.Maintenance.EntityTables;

/// <summary>How a field is typed, checked and sent to its procedure.</summary>
public enum EntityFieldKind
{
    /// <summary>Text, trimmed and upper-cased as the desktop's ChkStr did.</summary>
    Text,

    /// <summary>Text kept as typed (trimmed only).</summary>
    PlainText,

    /// <summary>A dd/mm/yyyy date.</summary>
    Date,

    /// <summary>An amount.</summary>
    Money,

    /// <summary>A whole number.</summary>
    Integer,
}

/// <summary>One field of a tab: its key (the JSON name and the procedure parameter), label, checks and where its choices come from.</summary>
/// <param name="Key">JSON name and procedure parameter.</param>
/// <param name="Label">The caption on the screen.</param>
/// <param name="Max">The longest text the column takes (characters).</param>
/// <param name="Kind">How it is typed.</param>
/// <param name="Required">The desktop's message when it is empty (null when optional). Checked in the order of the fields.</param>
/// <param name="Choices">Fixed values ("code - label") when it is a drop-down of fixed values.</param>
/// <param name="Lookup">The name of the list (genisis.EntityTables_Lookup) when it is a drop-down of a table.</param>
/// <param name="IsKey">Part of the record's key: given on Add, fixed on Edit.</param>
/// <param name="Generated">Given by the server on Add (shown, never typed).</param>
/// <param name="FixedOnEdit">Not part of the key but locked on Edit, as the desktop's Edit locked it.</param>
/// <param name="Section">The form section it is shown in.</param>
public sealed record EntityField(
    string Key, string Label, int Max, EntityFieldKind Kind = EntityFieldKind.Text, string? Required = null, string[]? Choices = null,
    string? Lookup = null, bool IsKey = false, bool Generated = false, bool FixedOnEdit = false, string Section = "Details");

/// <summary>A search criterion of a tab.</summary>
/// <param name="Key">The procedure parameter.</param>
/// <param name="Label">The caption.</param>
/// <param name="Choices">Fixed values, when a drop-down.</param>
/// <param name="Lookup">The list, when a drop-down of a table.</param>
/// <param name="Exact">Compared exactly (the desktop's "="), not with LIKE.</param>
public sealed record EntitySearchField(string Key, string Label, string[]? Choices = null, string? Lookup = null, bool Exact = false);

/// <summary>A column of a tab's list.</summary>
public sealed record EntityColumn(string Key, string Label);

/// <summary>One tab of Maintenance > Entity: its fields, search, list and procedures (genisis.Entity{Procedure}_Search / _Get / _Save / _Delete).</summary>
/// <param name="Name">The route name.</param>
/// <param name="Title">The tab caption (the desktop's).</param>
/// <param name="Procedure">The procedure stem.</param>
/// <param name="Fields">The form's fields, in the desktop's order of checks.</param>
/// <param name="Search">The search criteria.</param>
/// <param name="Columns">The list's columns.</param>
/// <param name="CanDelete">Whether the tab offers Delete.</param>
/// <param name="Note">What the screen says about the tab (a difference from the desktop).</param>
public sealed record EntityTable(
    string Name, string Title, string Procedure, EntityField[] Fields, EntitySearchField[] Search, EntityColumn[] Columns, bool CanDelete = true, string? Note = null)
{
    /// <summary>The fields that name a record.</summary>
    public IEnumerable<EntityField> KeyFields => Fields.Where(f => f.IsKey);
}

/// <summary>The tabs of legacy frmMaintenanceGeneral ("Entity Maintenance") other than Hospital Info, with the desktop's messages.</summary>
public static class EntityTableCatalog
{
    private static readonly string[] YesNo = ["N - No", "Y - Yes"];

    private static EntityField T(string key, string label, int max, string section = "Details") => new(key, label, max, Section: section);

    /// <summary>Every tab, in the desktop's tab order.</summary>
    public static readonly EntityTable[] Tables =
    [
        new("access-fees", "Access Fees", "AccessFee",
        [
            new("id", "Index", 20, EntityFieldKind.PlainText, IsKey: true, Generated: true),
            new("serviceProvider", "Service Provider", 2, Required: "Please Enter Service Provider Code", Lookup: "serviceProvider", FixedOnEdit: true),
            new("health", "Health Type", 1, Required: "Please Enter Health Code", Lookup: "health", FixedOnEdit: true),
            new("insured", "Insured Type", 2, Required: "Please Enter Insured Type", Lookup: "insured", FixedOnEdit: true),
            new("providerCharges", "Provider Charges", 30, EntityFieldKind.Money, "Please Enter Provider Charges"),
            new("caseCharges", "Case Charges", 30, EntityFieldKind.Money, "Please Enter Case Charges"),
            new("accessDate", "Access Date", 10, EntityFieldKind.Date, "Please Enter Access Date", FixedOnEdit: true),
            new("accessVersion", "Access Version", 20, EntityFieldKind.PlainText, Generated: true),
        ],
        [new("serviceProvider", "Service Provider", Lookup: "serviceProvider"), new("insured", "Insured Type", Lookup: "insured"), new("health", "Health Type", Lookup: "health")],
        [new("serviceProvider", "Service Provider"), new("health", "Health"), new("insured", "Insured"), new("providerCharges", "Provider Charges"),
         new("caseCharges", "Case Charges"), new("accessDate", "Access Date"), new("accessVersion", "Version")]),

        new("payors", "Payor Info", "Payor",
        [
            new("health", "Health Type", 2, Required: "Please Enter Health Type", Lookup: "health", FixedOnEdit: true),
            new("code", "Payor Code", 2, Required: "Please Enter Payor Code", IsKey: true),
            new("payorGroup", "Payor Group", 3, Required: "Please Enter Payor Group Code", Lookup: "payorGroup", FixedOnEdit: true),
            new("name", "Payor Name", 100, Required: "Please Enter Payor Name"),
            new("address1", "Address 1", 50, Required: "Please Enter Payor Address", Section: "Address"),
            T("address2", "Address 2", 50, "Address"), T("address3", "Address 3", 50, "Address"),
            T("ceo", "CEO", 60, "Contact"), T("contact", "Contact Person", 60, "Contact"), T("admissionContact", "Admission Contact", 60, "Contact"),
            T("telNo", "Tel No", 12, "Contact"), T("faxNo", "Fax No", 12, "Contact"), T("email", "Email", 50, "Contact"), T("homepage", "Homepage", 150, "Contact"),
            new("effectiveDate", "Effective Date", 10, EntityFieldKind.Date, Section: "Settings"),
            new("conversion", "Conversion", 1, Choices: YesNo, Section: "Settings"), new("rbTax", "R&B Tax", 1, Choices: YesNo, Section: "Settings"),
            new("prePost", "Pre/Post", 1, Choices: YesNo, Section: "Settings"), new("coPayment", "Co-Payment", 1, Choices: YesNo, Section: "Settings"),
            new("cancelStatus", "Member Cancel Status", 1, Choices: YesNo, Section: "Settings"),
        ],
        [new("code", "Payor Code"), new("name", "Payor Name"), new("payorGroup", "Payor Group", Lookup: "payorGroup"), new("health", "Health Type", Lookup: "health")],
        [new("health", "Health"), new("code", "Payor Code"), new("name", "Payor Name"), new("payorGroup", "Payor Group"), new("telNo", "Tel No"), new("contact", "Contact")]),

        new("branches", "Payor Branch", "Branch",
        [
            new("payor", "Payor", 2, Required: "Please Enter Payor Code", Lookup: "payor", IsKey: true),
            new("branch", "Branch (City)", 3, Required: "Please Enter Branch Code", Lookup: "city", IsKey: true),
            new("address1", "Address 1", 50, Required: "Please Enter Branch Address", Section: "Address"),
            T("address2", "Address 2", 50, "Address"), T("address3", "Address 3", 50, "Address"),
            T("telNo", "Tel No", 12, "Contact"), T("faxNo", "Fax No", 12, "Contact"), T("email", "Email", 50, "Contact"),
            T("manager", "Manager", 50, "Contact"), T("contact", "Contact Person", 50, "Contact"),
            new("name", "Branch Name", 50, EntityFieldKind.PlainText, Generated: true),
        ],
        [new("branch", "Branch (City)", Lookup: "city"), new("payor", "Payor", Lookup: "payor")],
        [new("payor", "Payor"), new("branch", "Branch"), new("name", "Branch Name"), new("address1", "Address 1"), new("address2", "Address 2"), new("address3", "Address 3")],
        Note: "The branch name is the payor's company name, as the desktop saved it."),

        new("service-providers", "Service Provider", "ServiceProvider",
        [
            new("code", "Service Provider Code", 2, Required: "Please Enter Service Provider Code", IsKey: true),
            new("name", "Service Provider Name", 50, Required: "Please Enter Service Provider Name"),
            new("address1", "Address 1", 50, Required: "Please Enter Service Provider Address", Section: "Address"),
            T("address2", "Address 2", 50, "Address"), T("address3", "Address 3", 50, "Address"),
            T("contact", "Contact Person", 200, "Contact"), T("telNo1", "Tel No 1", 12, "Contact"), T("telNo2", "Tel No 2", 12, "Contact"),
            T("faxNo1", "Fax No 1", 12, "Contact"), T("faxNo2", "Fax No 2", 12, "Contact"), T("tollFree", "Toll Free", 15, "Contact"),
            T("remark", "Remark", 500, "Other"),
        ],
        [new("code", "Service Provider Code"), new("name", "Service Provider Name")],
        [new("code", "Code"), new("name", "Service Provider Name"), new("telNo1", "Tel No"), new("contact", "Contact")]),

        new("hospital-groups", "Hospital Group", "HospitalGroup",
        [
            new("code", "Hospital Group Code", 8, Required: "Please Enter Hospital Group Code", IsKey: true),
            new("name", "Hospital Group Name", 200, Required: "Please Enter Hospital Group Name"),
            T("description", "Description", 200),
        ],
        [new("code", "Hospital Group Code"), new("name", "Hospital Group Name")],
        [new("code", "Code"), new("name", "Hospital Group Name"), new("description", "Description")]),

        new("group-companies", "Group Company", "GroupCompany",
        [
            new("code", "Group Company Code", 10, EntityFieldKind.PlainText, IsKey: true, Generated: true),
            new("name", "Company Name", 250, Required: "Please Enter Company Name", FixedOnEdit: true),
            new("payor", "Payor", 2, Required: "Please Enter Payor Code", Lookup: "payor", IsKey: true),
            new("address1", "Address 1", 100, Required: "Please Enter Group Company Address", Section: "Address"),
            T("address2", "Address 2", 100, "Address"), T("address3", "Address 3", 100, "Address"),
            T("admissionContact", "Admission Contact", 50, "Contact"), T("contact", "Contact Person", 50, "Contact"), T("ceo", "CEO", 50, "Contact"),
            T("phone", "Phone", 15, "Contact"), T("fax", "Fax", 15, "Contact"), T("email", "Email", 50, "Contact"), T("homepage", "Homepage", 50, "Contact"),
            new("effectiveDate", "Effective Date", 10, EntityFieldKind.Date, "Please Enter Effective Date", Section: "Settings"),
            new("status", "Status", 1, Required: "Please Enter Status", Choices: ["B - Both", "I - In-Patient", "O - Out-Patient"], Section: "Settings"),
            new("tax", "Tax", 1, Choices: YesNo, Section: "Settings"), new("conversion", "Conversion", 1, Choices: YesNo, Section: "Settings"),
            new("prePost", "Pre/Post", 1, Choices: YesNo, Section: "Settings"),
        ],
        [new("code", "Group Company Code"), new("name", "Company Name"), new("payor", "Payor", Lookup: "payor")],
        [new("code", "Code"), new("name", "Company Name"), new("payor", "Payor"), new("status", "Status"), new("effectiveDate", "Effective Date")],
        CanDelete: false,
        Note: "The code is the first letter of the name and the next number of that letter. A group company is kept per payor. Delete is not offered: "
            + "the desktop's check always found the company itself, so it never deleted one."),

        new("payor-groups", "Payor Group", "PayorGroup",
        [
            new("code", "Payor Group Code", 3, Required: "Please Enter Payor Group Code", IsKey: true),
            new("name", "Payor Group Name", 200, Required: "Please Enter Payor Group Name"),
            T("description", "Description", 200),
        ],
        [new("code", "Payor Group Code"), new("name", "Payor Group Name")],
        [new("code", "Code"), new("name", "Payor Group Name"), new("description", "Description")]),

        new("clinics", "Clinic Info", "Clinic",
        [
            new("code", "Clinic Code", 10, EntityFieldKind.PlainText, IsKey: true, Generated: true),
            new("name", "Clinic Name", 100, Required: "Please Enter Clinic Name"),
            new("initial", "Clinic Initial", 50, Required: "Please Enter Clinic Initial", FixedOnEdit: true),
            new("type", "Clinic Type", 1, Required: "Please Enter Clinic Type", Choices: ["G - General Practisional", "S - Specialised"]),
            new("address1", "Address 1", 200, Required: "Please Enter Clinic Address", Section: "Address"),
            new("benefitType", "Benefit Type", 1, EntityFieldKind.Integer, "Please Enter Benefit Type", ["1 - Standard", "2 - Clinic", "3 - Plan"]),
            new("receivedDate", "Received Date", 10, EntityFieldKind.Date, "Please Enter Received Date!"),
            new("state", "State", 30, Required: "Please Enter State", Lookup: "stateName", Section: "Address"),
            new("postCode", "Post Code", 5, Required: "Please Enter PostCode", Section: "Address"),
            new("city", "City", 30, Required: "Please Enter City", Lookup: "cityName", Section: "Address"),
            new("panel", "Panel", 1, Required: "Please Enter Panel", Choices: ["Y - Yes", "N - No", "D - Declined", "C - Confirmed"]),
            new("open24Hours", "24 Hours", 1, Required: "Please Enter Clinic Operating Hours", Choices: ["Y - Yes", "N - No"]),
            new("clinicGroup", "Clinic Group", 6, Lookup: "clinicGroup"),
            new("xray", "X-Ray", 1, Choices: ["Y - Yes", "N - No"]),
            T("address2", "Address 2", 200, "Address"), T("address3", "Address 3", 200, "Address"),
            T("phone", "Phone", 15, "Contact"), T("fax", "Fax", 15, "Contact"), T("email", "Email", 1000, "Contact"), T("homepage", "Homepage", 50, "Contact"),
            T("contact", "Representative", 200, "Contact"), T("doctorName", "Doctor", 200, "Contact"),
            new("doctors", "No. of Doctors", 9, EntityFieldKind.Integer, Section: "Other"), T("formRef", "Form Ref.", 50, "Other"),
            T("bankAccount", "Bank Account", 25, "Bank"), T("bankName", "Bank Name", 50, "Bank"), T("bankBranch", "Bank Branch", 50, "Bank"),
            T("accountPerson", "Account Person", 50, "Bank"), T("remark", "Remark", 1500, "Other"),
        ],
        [new("initial", "Clinic Initial"), new("name", "Clinic Name"), new("panel", "Panel", ["Y - Yes", "N - No", "D - Declined", "C - Confirmed"]),
         new("clinicGroup", "Clinic Group", Lookup: "clinicGroup"), new("type", "Clinic Type", ["G - General Practisional", "S - Specialised"]),
         new("open24Hours", "24 Hours", ["Y - Yes", "N - No"])],
        [new("code", "Code"), new("name", "Clinic Name"), new("initial", "Initial"), new("clinicGroup", "Group"), new("type", "Type"), new("city", "City"),
         new("state", "State"), new("panel", "Panel"), new("phone", "Phone")],
        Note: "The code is the first letter of the initial and the next number of that letter."),

        new("agents", "Agent Maintenance", "Agent",
        [
            new("code", "Agent Code", 15, Required: "Please Enter Agent Code", IsKey: true),
            new("description", "Agent Description", 100, Required: "Please Enter Agent Description"),
        ],
        [new("code", "Agent Code", Exact: true)],
        [new("code", "Agent Code"), new("description", "Description")]),

        new("special-approvals", "Special Approval", "SpecialApproval",
        [
            new("code", "Special Approval Code", 2, Required: "Please Enter Special Approval Code", IsKey: true),
            new("description", "Description", 50, Required: "Please Enter Special Approval Description"),
        ],
        [new("code", "Special Approval Code", Exact: true)],
        [new("code", "Code"), new("description", "Description")]),

        new("rec-modes", "Invoice Rec. Mode", "RecMode",
        [
            new("code", "Rec. Mode Code", 2, Required: "Please Enter Rec. Mode Code", IsKey: true),
            new("description", "Description", 30, Required: "Please Enter Rec. Mode Description"),
        ],
        [new("code", "Rec. Mode Code", Exact: true)],
        [new("code", "Code"), new("description", "Description")]),
    ];

    /// <summary>The lists the drop-downs read (genisis.EntityTables_Lookup).</summary>
    public static readonly string[] Lookups = ["health", "insured", "payorGroup", "payor", "city", "cityName", "stateName", "serviceProvider", "clinicGroup"];

    /// <summary>The tab with this route name, or null.</summary>
    public static EntityTable? Find(string name) => Tables.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
}
