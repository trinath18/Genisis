namespace Genisis.MemberApi.Letters;

/// <summary>A guarantee letter or a request for one, in the list.</summary>
public sealed record LetterRow
{
    /// <summary>The request's reference, or the letter number when the hospital asked for it.</summary>
    public string Ref { get; init; } = "";
    /// <summary>Whose letter.</summary>
    public string CoverId { get; init; } = "";
    /// <summary>Patient's name.</summary>
    public string? Patient { get; init; }
    /// <summary>Hospital.</summary>
    public string? Hospital { get; init; }
    /// <summary>Admission date.</summary>
    public DateTime? AdmissionDate { get; init; }
    /// <summary>When the member asked; null when the hospital did.</summary>
    public DateTime? SentOn { get; init; }
    /// <summary>Number of the letter issued.</summary>
    public string? LetterNo { get; init; }
    /// <summary>When it was issued.</summary>
    public DateTime? IssuedOn { get; init; }
    /// <summary>Amount guaranteed.</summary>
    public decimal? Amount { get; init; }
    /// <summary><c>Submitted</c>, <c>UnderReview</c>, <c>InfoNeeded</c>, <c>Approved</c>, <c>Rejected</c> or <c>Closed</c>.</summary>
    public string Status { get; init; } = "";
    /// <summary>What is needed from the member.</summary>
    public string? Note { get; init; }
}

/// <summary>One letter or request.</summary>
public sealed record Letter
{
    /// <summary>The request's reference, or the letter number.</summary>
    public string Ref { get; init; } = "";
    /// <summary>Whose letter.</summary>
    public string CoverId { get; init; } = "";
    /// <summary>Patient's name.</summary>
    public string? Patient { get; init; }
    /// <summary>Relationship to the principal.</summary>
    public string? Relationship { get; init; }
    /// <summary>Patient's date of birth.</summary>
    public DateTime? DateOfBirth { get; init; }
    /// <summary>Hospital.</summary>
    public string? Hospital { get; init; }
    /// <summary>Admission date.</summary>
    public DateTime? AdmissionDate { get; init; }
    /// <summary>When the member asked.</summary>
    public DateTime? SentOn { get; init; }
    /// <summary>The case, once registered.</summary>
    public string? CaseNo { get; init; }
    /// <summary>Number of the letter issued.</summary>
    public string? LetterNo { get; init; }
    /// <summary>When it was issued.</summary>
    public DateTime? IssuedOn { get; init; }
    /// <summary>Amount guaranteed.</summary>
    public decimal? Amount { get; init; }
    /// <summary>What the letter is for, such as Admission or Discharge.</summary>
    public string? Purpose { get; init; }
    /// <summary>Status, as in the list.</summary>
    public string Status { get; init; } = "";
    /// <summary><c>Planned</c>, <c>DaySurgery</c> or <c>Maternity</c>.</summary>
    public string? AdmissionType { get; init; }
    /// <summary>Expected nights.</summary>
    public int? Nights { get; init; }
    /// <summary>Reason for admission.</summary>
    public string? Reason { get; init; }
    /// <summary>Treating doctor.</summary>
    public string? Doctor { get; init; }
    /// <summary>The hospital's estimate.</summary>
    public decimal? Estimate { get; init; }
    /// <summary>Contact phone given.</summary>
    public string? Phone { get; init; }
}

/// <summary>Something that happened to a request.</summary>
public sealed record LetterEvent
{
    /// <summary>Status after it.</summary>
    public string Status { get; init; } = "";
    /// <summary>Message.</summary>
    public string? Note { get; init; }
    /// <summary>When.</summary>
    public DateTime At { get; init; }
    /// <summary>The member did it.</summary>
    public bool ByMember { get; init; }
}

/// <summary>A document sent with a request.</summary>
public sealed record LetterDocument
{
    /// <summary>File name.</summary>
    public string FileName { get; init; } = "";
    /// <summary>Size.</summary>
    public int Bytes { get; init; }
    /// <summary>When it was sent.</summary>
    public DateTime UploadedAt { get; init; }
}

/// <summary>A letter with its history.</summary>
/// <param name="Letter">The letter or request.</param>
/// <param name="Events">Oldest first.</param>
/// <param name="Documents">Oldest first.</param>
/// <param name="ValidUntil">Last admission date, when the portal has a rule for it.</param>
public sealed record LetterDetail(Letter Letter, IReadOnlyList<LetterEvent> Events, IReadOnlyList<LetterDocument> Documents, DateOnly? ValidUntil = null);

/// <summary>A new request.</summary>
public sealed record LetterRequest
{
    /// <summary>Who it is for.</summary>
    public string? CoverId { get; init; }
    /// <summary>Hospital code.</summary>
    public string? HospitalCode { get; init; }
    /// <summary><c>Planned</c>, <c>DaySurgery</c> or <c>Maternity</c>.</summary>
    public string? AdmissionType { get; init; }
    /// <summary>Admission date, today to 90 days ahead.</summary>
    public DateOnly? AdmissionDate { get; init; }
    /// <summary>Nights, 0 to 60.</summary>
    public int? Nights { get; init; }
    /// <summary>Reason for admission.</summary>
    public string? Reason { get; init; }
    /// <summary>Treating doctor, optional.</summary>
    public string? Doctor { get; init; }
    /// <summary>The hospital's estimate.</summary>
    public decimal? Estimate { get; init; }
    /// <summary>Contact phone, optional.</summary>
    public string? Phone { get; init; }

    /// <summary>The member's mistakes, by field. The app checks the same rules; this is the check that counts.</summary>
    public Dictionary<string, string[]> Errors(DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();
        void Check(string field, bool wrong, string message)
        {
            if (wrong) errors.TryAdd(field, [message]);
        }

        Check("coverId", string.IsNullOrWhiteSpace(CoverId) || CoverId.Length > 5, "Choose who the letter is for.");
        Check("hospitalCode", string.IsNullOrWhiteSpace(HospitalCode) || HospitalCode.Length > 10, "Choose a hospital.");
        Check("admissionType", AdmissionType is not ("Planned" or "DaySurgery" or "Maternity"), "Choose the admission type.");
        Check("admissionDate", AdmissionDate is null, "Choose the admission date.");
        Check("admissionDate", AdmissionDate < today, "The date can’t be in the past. For an emergency, the hospital contacts us directly.");
        Check("admissionDate", AdmissionDate > today.AddDays(90), "Requests open 90 days before admission.");
        Check("nights", Nights is not (>= 0 and <= 60), "Enter 0 to 60 nights (0 for day surgery).");
        Check("reason", (Reason?.Trim().Length ?? 0) < 5, "Add a short reason, at least a few words.");
        Check("reason", Reason?.Trim().Length > 500, "Keep the reason under 500 characters.");
        Check("doctor", Doctor?.Trim().Length > 120, "That name is too long.");
        Check("estimate", Estimate is not (> 0 and <= 9_999_999), "Enter the hospital’s estimate.");
        Check("phone", Phone?.Trim().Length > 30, "That number is too long.");
        return errors;
    }
}

/// <summary>The answer to a new request.</summary>
/// <param name="Ref">Its reference.</param>
public sealed record LetterCreated(string Ref);

/// <summary>The member's answer when information is needed.</summary>
/// <param name="Note">Message to the staff.</param>
public sealed record LetterReply(string? Note);
