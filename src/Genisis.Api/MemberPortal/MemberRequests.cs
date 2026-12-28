using FluentValidation;
using Genisis.Api.Common;

namespace Genisis.Api.MemberPortal;

// What letter requests and claims from members have in common.

/// <summary>Something that happened to a request.</summary>
public record MemberRequestEvent
{
    /// <summary>Status after it.</summary>
    public string Status { get; set; } = "";

    /// <summary>The message.</summary>
    public string? Note { get; set; }

    /// <summary>The staff user; null for the member.</summary>
    public string? ByUser { get; set; }

    /// <summary>When.</summary>
    public DateTime At { get; set; }
}

/// <summary>A document the member attached.</summary>
public record MemberRequestDocument
{
    /// <summary>Document number.</summary>
    public int DocumentId { get; set; }

    /// <summary>File name.</summary>
    public string FileName { get; set; } = "";

    /// <summary>PDF, JPEG or PNG; the portal checked the content.</summary>
    public string ContentType { get; set; } = "";

    /// <summary>Size.</summary>
    public int Bytes { get; set; }

    /// <summary>When it was sent.</summary>
    public DateTime UploadedAt { get; set; }
}

/// <summary>A document's content.</summary>
public record MemberRequestFile
{
    /// <summary>File name.</summary>
    public string FileName { get; set; } = "";

    /// <summary>Content type.</summary>
    public string ContentType { get; set; } = "";

    /// <summary>The file.</summary>
    public byte[] Content { get; set; } = [];
}

/// <summary>A message the member will read.</summary>
public class MemberRequestNote
{
    /// <summary>What is needed, or why it is declined.</summary>
    public string? Note { get; set; }
}

/// <summary>The case registered for a member's request or claim.</summary>
public class MemberRequestCase
{
    /// <summary>Case number.</summary>
    public string? CaseNo { get; set; }
}

/// <summary>The member must be told something.</summary>
public sealed class MemberRequestNoteValidator : RequestValidator<MemberRequestNote>
{
    /// <summary>Declares the rules.</summary>
    public MemberRequestNoteValidator()
    {
        RuleFor(r => r.Note).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Please Enter a Message for the Member");
        RuleFor(r => r.Note).MaximumLength(1000).WithMessage("The message is too long.");
    }
}

/// <summary>A case number is needed.</summary>
public sealed class MemberRequestCaseValidator : RequestValidator<MemberRequestCase>
{
    /// <summary>Declares the rules.</summary>
    public MemberRequestCaseValidator()
    {
        RuleFor(r => r.CaseNo).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Please Enter Case No");
        RuleFor(r => r.CaseNo).MaximumLength(15).WithMessage("Case No is too long.");
    }
}

/// <summary>Registers the member portal's staff side.</summary>
public static class MemberPortalServiceCollectionExtensions
{
    /// <summary>Adds the repositories and the services.</summary>
    public static IServiceCollection AddMemberPortalScreens(this IServiceCollection services)
    {
        services.AddSingleton<IMemberLetterRepository, MemberLetterRepository>();
        services.AddScoped<MemberLetterService>();
        services.AddSingleton<IMemberClaimRepository, MemberClaimRepository>();
        services.AddScoped<MemberClaimService>();
        return services;
    }
}
