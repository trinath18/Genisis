using System.Globalization;
using FluentValidation;
using Genisis.Api.Common;

namespace Genisis.Api.Worksheet.Engine;

/// <summary>A limit the user typed into the Limit column of the worksheet grid (the desktop's <c>FGrid_Click</c> input box on column 4).</summary>
public sealed record LimitEdit
{
    /// <summary>Grid row, 1 to 29.</summary>
    public int Slot { get; set; }

    /// <summary>What the user typed: an amount, <c>FULL</c> or other text.</summary>
    public string? Text { get; set; }

    /// <summary>
    /// The user answered Y to "Increase Approval Limit": the limit is paid although nothing was invoiced (the desktop's <c>GetMax</c>). Only read when the limit is an amount above zero and the row's actual amount
    /// is zero, the only time the desktop asks.
    /// </summary>
    public bool PayMember { get; set; }
}

/// <summary>The limits typed into a worksheet grid, as a request body.</summary>
public sealed record LimitEditsRequest
{
    /// <summary>The limits typed, one per grid row.</summary>
    public List<LimitEdit> Limits { get; set; } = [];
}

/// <summary>
/// The desktop's rules for a limit typed into the worksheet grid (<c>FGrid_Click</c> of <c>frmWorksheetRegGST2015</c> and <c>frmWorksheetAdj2013</c>): the limit cell takes the text (an amount formatted
/// <c>#,#0.00;(#,#0.00)</c>, anything else in capitals); the approved cell is the actual amount held to an amount (<c>GetMin</c>), or the amount itself when the user asked to pay it with nothing invoiced
/// (<c>GetMax</c>), and the whole actual amount for any text; the member cell is the approved less the hospital amount (<c>DueToFromMBM</c>). The column totals and the summary rows (<c>getFinalTotal</c>) are
/// then worked out again.
/// </summary>
public static class LimitEditRules
{
    /// <summary>The message of a limit typed while the case's claimability does not allow it.</summary>
    public const string CheckClaimability = "Please Check Claimability!";

    /// <summary>The most characters a saved limit holds (<c>ClaimLimit</c>'s columns are <c>nvarchar(15)</c>).</summary>
    public const int MaxLength = 15;

    /// <summary>The claimabilities under which the grid cannot be changed: Repudiated, Cancelled, Not Decided, Not Decided/Rejected, Pay&amp;Claim/Rejected.</summary>
    public static readonly IReadOnlySet<string> Locked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RR", "CC", "NN", "NR", "PR" };

    /// <summary>Whether limits can be typed for a case of this claimability.</summary>
    public static bool Editable(string? claimability) => !Locked.Contains(claimability?.Trim() ?? "");

    /// <summary>VB's <c>Format(x, "#,#0.00;(#,#0.00)")</c>: thousands separated, two decimals, a negative amount in brackets.</summary>
    public static string Money(decimal value)
    {
        var text = Math.Abs(value).ToString("#,##0.00", CultureInfo.InvariantCulture);
        return value < 0 ? $"({text})" : text;
    }

    /// <summary>The text the limit cell takes: an amount formatted, other text in capitals; <c>null</c> for nothing typed (the input box cancelled: no change).</summary>
    public static string? Text(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed)) return null;
        return WorksheetRules.TryParseLimit(typed, out var amount) ? Money(amount) : typed.Trim().ToUpperInvariant();
    }

    /// <summary>Whether the desktop asks "Increase Approval Limit (Y/N)" for what was typed: an amount above zero on a row with nothing invoiced.</summary>
    public static bool AsksToIncrease(string? typed, decimal actual) => WorksheetRules.TryParseLimit(typed, out var amount) && amount > 0m && actual == 0m;

    /// <summary>The approved amount of a row after a limit is typed: an amount holds the actual to it (or, answered Y, pays it), any text lets the whole actual amount through.</summary>
    public static decimal Approved(decimal actual, string? typed, bool payMember)
    {
        if (!WorksheetRules.TryParseLimit(typed, out _)) return actual;
        return Math.Round(WorksheetRules.Approve(actual, typed, payMember && AsksToIncrease(typed, actual)), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>The grid with the typed limits applied, the last for a row winning; rows without one keep what they had. The column totals are added up again.</summary>
    public static WorksheetEvaluation Apply(WorksheetEvaluation grid, IEnumerable<LimitEdit>? edits)
    {
        var bySlot = new Dictionary<int, LimitEdit>();
        foreach (var edit in edits ?? []) if (Text(edit.Text) is not null) bySlot[edit.Slot] = edit;
        if (bySlot.Count == 0) return grid;
        var lines = grid.Lines.Select((l) =>
        {
            if (!bySlot.TryGetValue(l.Slot, out var edit)) return l;
            var approved = Approved(l.Actual, edit.Text, edit.PayMember);
            return l with { Limit = Text(edit.Text), Approved = approved, ToMember = approved - l.ToHospital };
        }).ToList();
        return new WorksheetEvaluation(lines, new WorksheetTotals(lines.Sum((l) => l.Actual), lines.Sum((l) => l.Approved), lines.Sum((l) => l.ToHospital), lines.Sum((l) => l.ToMember)));
    }

    /// <summary>A calculation with the typed limits applied: the grid, the co-payment and the summary rows worked out again (<c>getFinalTotal</c>). Without limits it is returned as it is.</summary>
    public static WorksheetCalculation Apply(WorksheetCalculation calc, IReadOnlyCollection<LimitEdit>? edits)
    {
        var grid = Apply(calc.Grid, edits);
        if (ReferenceEquals(grid, calc.Grid)) return calc;
        var coPayment = CoPaymentRules.CoPayment(grid, calc.Terms);
        var limits = grid.Lines.Where((l) => !string.IsNullOrEmpty(l.Limit)).ToDictionary((l) => l.Slot, (l) => l.Limit!);
        return calc with { Grid = grid, Final = WorksheetRules.Final(grid, coPayment, calc.PreviousBalance), CoPayment = coPayment, Limits = limits };
    }

    /// <summary>Throws the desktop's "Please Check Claimability!" when limits were typed for a case whose claimability does not allow it.</summary>
    public static void CheckEditable(string? claimability, IReadOnlyCollection<LimitEdit>? edits)
    {
        if (edits is { Count: > 0 } && !Editable(claimability)) throw new BusinessRuleException(CheckClaimability);
    }
}

/// <summary>Checks one typed limit: a grid row and text the limit column can hold.</summary>
public sealed class LimitEditValidator : AbstractValidator<LimitEdit>
{
    /// <summary>Sets up the rules.</summary>
    public LimitEditValidator()
    {
        RuleFor((e) => e.Slot).InclusiveBetween(1, 29).WithMessage("The worksheet row must be between 1 and 29.");
        RuleFor((e) => e.Text).Must((t) => (LimitEditRules.Text(t) ?? "").Length <= LimitEditRules.MaxLength)
            .WithMessage($"A limit can have at most {LimitEditRules.MaxLength} characters.");
    }
}

/// <summary>Checks the typed limits of a request.</summary>
public sealed class LimitEditsRequestValidator : AbstractValidator<LimitEditsRequest>
{
    /// <summary>Sets up the rules.</summary>
    public LimitEditsRequestValidator()
    {
        RuleFor((r) => r.Limits).NotNull().Must((l) => l.Count <= 29).WithMessage("At most 29 limits can be sent.");
        RuleForEach((r) => r.Limits).SetValidator(new LimitEditValidator());
    }
}
