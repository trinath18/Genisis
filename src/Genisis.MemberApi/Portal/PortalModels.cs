namespace Genisis.MemberApi.Portal;

/// <summary>What the app needs before anyone signs in.</summary>
/// <param name="BrandName">Name of the portal.</param>
/// <param name="Currency">ISO currency of the amounts.</param>
/// <param name="SupportEmail">Help address, if there is one.</param>
/// <param name="SupportPhone">Help line, if there is one.</param>
/// <param name="MaxDocumentMegabytes">Largest document that can be attached.</param>
public sealed record PortalConfig(string BrandName, string Currency, string? SupportEmail, string? SupportPhone, int MaxDocumentMegabytes);

/// <summary>The membership's policy.</summary>
public sealed record Policy
{
    /// <summary>Membership number.</summary>
    public string MemberNo { get; init; } = "";
    /// <summary>Policy number.</summary>
    public string? PolicyNo { get; init; }
    /// <summary>The principal's name.</summary>
    public string? Name { get; init; }
    /// <summary><c>Active</c>, <c>NotStarted</c>, <c>Suspended</c> or <c>Ended</c>.</summary>
    public string State { get; init; } = "";
    /// <summary>First day of the policy year.</summary>
    public DateTime? StartDate { get; init; }
    /// <summary>Last day of the policy year.</summary>
    public DateTime? EndDate { get; init; }
    /// <summary>Product or plan name.</summary>
    public string? PlanName { get; init; }
    /// <summary>Plan code.</summary>
    public string? PlanCode { get; init; }
    /// <summary>Room the plan pays for.</summary>
    public string? RoomType { get; init; }
    /// <summary>Employer, for a group policy.</summary>
    public string? GroupCompany { get; init; }
    /// <summary>The insurer.</summary>
    public string? Payor { get; init; }
    /// <summary>Only panel hospitals can be used.</summary>
    public bool PanelOnly { get; init; }
}

/// <summary>Someone on the membership.</summary>
public sealed record Person
{
    /// <summary>Cover number: 00 is the principal.</summary>
    public string CoverId { get; init; } = "";
    /// <summary>Name.</summary>
    public string? Name { get; init; }
    /// <summary>Relationship to the principal.</summary>
    public string? Relationship { get; init; }
    /// <summary>Date of birth.</summary>
    public DateTime? DateOfBirth { get; init; }
    /// <summary>First covered.</summary>
    public DateTime? CoveredSince { get; init; }
    /// <summary>Last day of cover.</summary>
    public DateTime? CoverEnds { get; init; }
    /// <summary>When cover ended, if it has.</summary>
    public DateTime? EndedOn { get; init; }
    /// <summary><c>Active</c>, <c>NotStarted</c>, <c>Suspended</c> or <c>Ended</c>.</summary>
    public string State { get; init; } = "";
    /// <summary>Annual limit; null when the plan has none.</summary>
    public decimal? AnnualLimit { get; init; }
    /// <summary>Limit left; null when the plan has no limit.</summary>
    public decimal? LimitLeft { get; init; }
    /// <summary>The limit is shared with others on the membership.</summary>
    public bool SharesLimit { get; init; }
}

/// <summary>The policy and everyone on it.</summary>
/// <param name="Policy">The policy.</param>
/// <param name="People">The principal first.</param>
/// <param name="Today">Today, where the members are.</param>
public sealed record Overview(Policy Policy, IReadOnlyList<Person> People, DateOnly Today);

/// <summary>One line of the benefit schedule, as the plan has it.</summary>
public sealed record Benefit
{
    /// <summary>Benefit name.</summary>
    public string? Name { get; init; }
    /// <summary>Days covered.</summary>
    public int? Days { get; init; }
    /// <summary>Amount or wording, such as "250" or "As Charged".</summary>
    public string? Amount { get; init; }
    /// <summary>Limit per disability.</summary>
    public string? PerDisability { get; init; }
}

/// <summary>A hospital the member can use.</summary>
public sealed record Hospital
{
    /// <summary>Hospital code.</summary>
    public string Code { get; init; } = "";
    /// <summary>Name.</summary>
    public string? Name { get; init; }
    /// <summary>Town.</summary>
    public string? Town { get; init; }
    /// <summary>State.</summary>
    public string? State { get; init; }
    /// <summary>Phone.</summary>
    public string? Phone { get; init; }
    /// <summary>Address.</summary>
    public string? Address { get; init; }
}

/// <summary>A claim. The statuses are explained at <c>memberportal.Me_Claims</c>.</summary>
public record Claim
{
    /// <summary>Case number.</summary>
    public string ClaimNo { get; init; } = "";
    /// <summary>Whose claim.</summary>
    public string CoverId { get; init; } = "";
    /// <summary>Patient's name.</summary>
    public string? Patient { get; init; }
    /// <summary><c>Inpatient</c>, <c>Outpatient</c>, <c>FollowUp</c> or <c>PreHospitalisation</c>.</summary>
    public string Type { get; init; } = "";
    /// <summary>The member paid and is paid back.</summary>
    public bool Reimbursement { get; init; }
    /// <summary>Hospital.</summary>
    public string? Hospital { get; init; }
    /// <summary>Admission date.</summary>
    public DateTime? ServiceDate { get; init; }
    /// <summary>Discharge date.</summary>
    public DateTime? Discharged { get; init; }
    /// <summary>When the case was registered.</summary>
    public DateTime? Registered { get; init; }
    /// <summary>The bill; null until assessed.</summary>
    public decimal? Billed { get; init; }
    /// <summary>What the plan pays; null until assessed.</summary>
    public decimal? Approved { get; init; }
    /// <summary>The co-payment, part of what the plan does not pay.</summary>
    public decimal? CoPay { get; init; }
    /// <summary>When it was assessed.</summary>
    public DateTime? DecidedOn { get; init; }
    /// <summary>When it was paid in full.</summary>
    public DateTime? PaidOn { get; init; }
    /// <summary>Status.</summary>
    public string Status { get; init; } = "";
    /// <summary>Why it was rejected.</summary>
    public string? Note { get; init; }
    /// <summary>When it was rejected.</summary>
    public DateTime? RejectedOn { get; init; }
    /// <summary>Guarantee letter issued on the case.</summary>
    public string? LetterNo { get; init; }
}

/// <summary>One line of a claim's bill.</summary>
public sealed record ClaimItem
{
    /// <summary>Benefit.</summary>
    public string? Item { get; init; }
    /// <summary>Billed.</summary>
    public decimal Billed { get; init; }
    /// <summary>Approved.</summary>
    public decimal Approved { get; init; }
}

/// <summary>A claim with its bill.</summary>
/// <param name="Claim">The claim.</param>
/// <param name="Items">The bill; empty until assessed.</param>
public sealed record ClaimDetail(Claim Claim, IReadOnlyList<ClaimItem> Items);
