using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Genisis.Api.Invoice.BillCapture;

/// <summary>The labels of the bill's header and total, as the hospital prints them (any capitals; spaces and punctuation are not compared).</summary>
public sealed class BillHeaderLabels
{
    /// <summary>Bill / invoice number (the invoice's Invoice No).</summary>
    public string? BillNo { get; set; }

    /// <summary>Bill date (the invoice's Invoice Date).</summary>
    public string? BillDate { get; set; }

    /// <summary>The GL / LG reference, which carries the case number.</summary>
    public string? GlRef { get; set; }

    /// <summary>Admission date.</summary>
    public string? Admitted { get; set; }

    /// <summary>Discharge date.</summary>
    public string? Discharged { get; set; }

    /// <summary>The line of the amount the hospital asks for: the bill's total, which the lines used must add up to.</summary>
    public string? GrandTotal { get; set; }
}

/// <summary>Where a line of the bill goes.</summary>
public sealed class BillLineRule
{
    /// <summary><c>line</c>: a charge line with this description; <c>section</c>: every charge line under this heading (a line rule wins over its section).</summary>
    public string Kind { get; set; } = "line";

    /// <summary>
    /// The description or heading as printed. A <c>*</c> stands for any text, for lines that differ from bill to bill only in part, as a doctor's name:
    /// "DR * - CONSULTATION" takes every doctor's consultation line. A rule without <c>*</c> wins over one with.
    /// </summary>
    public string Text { get; set; } = "";

    /// <summary>The invoice field the amount goes to; empty for a heading that ends a section, or a line left out on purpose.</summary>
    public string? Field { get; set; }
}

/// <summary>How a hospital's bill is read (stored as JSON in <c>genisis.BillTemplate.Rules</c>).</summary>
public sealed class BillRules
{
    /// <summary>The text near the top of every bill page (as "FORMAT : SUMMARY"): pages without it are not read. Empty: every page is read.</summary>
    public string? PageMarker { get; set; }

    /// <summary>The amount columns of a charge line, left to right: <c>gross</c>, <c>discount</c>, <c>tax</c>, <c>net</c> (the amount used) or <c>other</c>.</summary>
    public List<string> Columns { get; set; } = ["gross", "discount", "tax", "net"];

    /// <summary>The header labels.</summary>
    public BillHeaderLabels Header { get; set; } = new();

    /// <summary>Where the lines go.</summary>
    public List<BillLineRule> Lines { get; set; } = [];

    /// <summary>The column roles.</summary>
    public static readonly string[] Roles = ["gross", "discount", "tax", "net", "other"];

    /// <summary>What a bill cannot be read without and the rules do not have yet; empty when they can be used.</summary>
    public List<string> Missing()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Header.BillNo)) missing.Add("the Bill No label");
        if (string.IsNullOrWhiteSpace(Header.GrandTotal)) missing.Add("the Grand Total label");
        if (!Lines.Any((l) => !string.IsNullOrWhiteSpace(l.Field))) missing.Add("a line or section rule that goes to an invoice field");
        return missing;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The rules as stored.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Stored rules; empty rules when there are none.</summary>
    public static BillRules FromJson(string? json) => string.IsNullOrWhiteSpace(json) ? new BillRules() : JsonSerializer.Deserialize<BillRules>(json, Json) ?? new BillRules();
}

/// <summary>The bill's header as read.</summary>
/// <param name="BillNo">Bill number.</param>
/// <param name="BillDate">Bill date.</param>
/// <param name="GlRef">GL reference as printed.</param>
/// <param name="CaseNo">The case number in the GL reference (two letters and eight digits).</param>
/// <param name="Admitted">Admission date.</param>
/// <param name="Discharged">Discharge date.</param>
/// <param name="GrandTotal">The bill's total.</param>
public record BillHeader(string? BillNo, DateTime? BillDate, string? GlRef, string? CaseNo, DateTime? Admitted, DateTime? Discharged, decimal? GrandTotal);

/// <summary>One line of the bill that carries amounts.</summary>
/// <param name="Page">Page number.</param>
/// <param name="Text">The description.</param>
/// <param name="Section">The heading it is under, of those the rules name.</param>
/// <param name="Amounts">The amounts, left to right.</param>
/// <param name="Net">The amount used (the net column).</param>
/// <param name="Field">The invoice field it goes to; null when no rule takes it.</param>
/// <param name="Rule">What took it: <c>line</c> or <c>section</c>.</param>
/// <param name="Problem">Why its amounts do not agree, when they do not.</param>
public record BillLine(int Page, string Text, string? Section, decimal[] Amounts, decimal? Net, string? Field, string? Rule, string? Problem);

/// <summary>A bill read with a template's rules.</summary>
/// <param name="Header">The header.</param>
/// <param name="Lines">Every line with amounts, in the bill's order.</param>
/// <param name="Headings">The lines without amounts (headings and wrapped text), for choosing section headings.</param>
/// <param name="Amounts">The invoice amounts: each field's lines added up; the hospital supplies detail is added into Hospital supplies and services too.</param>
/// <param name="LinesTotal">The lines used, added up.</param>
/// <param name="Pages">The pages read in full.</param>
/// <param name="Problems">What does not agree or was not found.</param>
public record BillReading(BillHeader Header, List<BillLine> Lines, List<string> Headings, Dictionary<string, decimal> Amounts, decimal LinesTotal, List<int> Pages, List<string> Problems);

/// <summary>Reads a bill's OCR text with a template's rules. No database and no OCR: the same text and rules always give the same reading.</summary>
public static partial class BillReader
{
    /// <summary>The invoice field the hospital supplies detail adds up into.</summary>
    public const string Services = "CLMServices";

    /// <summary>The hospital supplies detail fields (not in the invoice amount themselves: their sum is Hospital supplies and services).</summary>
    public static readonly HashSet<string> SupplyFields =
        InvoiceFields.Form.Where((f) => f.Key.EndsWith("HSS", StringComparison.Ordinal)).Select((f) => f.Key).ToHashSet();

    /// <summary>The fields a bill line can go to: the money fields the form lets one type (not the computed ones, the not-covered amounts or the totals with tax).</summary>
    public static readonly IReadOnlyList<InvoiceField> Targets =
        InvoiceFields.Form.Where((f) => f.Kind == InvoiceFieldKind.Money && !f.Computed && f.Section != "Not covered" && f.Tax != "old").ToList();

    [GeneratedRegex(@"^\(?-?[0-9][0-9,]*\.[0-9]{2}\)?$")]
    private static partial Regex AmountToken();

    [GeneratedRegex(@"(\d{1,2})[/.\-](\d{1,2})[/.\-](\d{4})")]
    private static partial Regex DateText();

    [GeneratedRegex(@"[A-Z]{2}[0-9O]{8}")]
    private static partial Regex CaseText();

    /// <summary>Text as compared: capitals and digits only.</summary>
    public static string Key(string? text)
    {
        var b = new StringBuilder();
        foreach (var c in text ?? "")
            if (char.IsLetterOrDigit(c)) b.Append(char.ToUpperInvariant(c));
        return b.ToString();
    }

    /// <summary>Text as matched against the rules: <see cref="Key"/> with the letters OCR mixes up made one (I, L and 1; O and 0), so "TotaI" is "Total".</summary>
    public static string Fold(string? text) => Key(text).Replace('L', 'I').Replace('1', 'I').Replace('0', 'O');

    /// <summary>Whether a printed text is a rule's text: the same once folded, or one letter apart (two for long texts) when OCR misread or dropped one.</summary>
    public static bool Same(string folded, string rule)
    {
        if (folded == rule) return true;
        if (rule.Length < 6) return false;
        var allowed = rule.Length >= 15 ? 2 : 1;
        return Math.Abs(folded.Length - rule.Length) <= allowed && Distance(folded, rule, allowed) <= allowed;
    }

    /// <summary>Edit distance, given up past <paramref name="limit"/>.</summary>
    private static int Distance(string a, string b, int limit)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) previous[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            var best = current[0];
            for (var j = 1; j <= b.Length; j++)
            {
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                best = Math.Min(best, current[j]);
            }
            if (best > limit) return best;
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }

    /// <summary>
    /// The rule a printed text is: the one it equals, else the one nearest within a letter or two (none when two are as near), else the first rule with a <c>*</c> whose pattern it fits.
    /// </summary>
    private static BillLineRule? Match(Dictionary<string, BillLineRule> rules, List<(Regex Pattern, BillLineRule Rule)> patterns, string text)
    {
        var folded = Fold(text);
        if (folded.Length == 0) return null;
        if (rules.TryGetValue(folded, out var exact)) return exact;
        var near = rules.Where((r) => Same(folded, r.Key)).Select((r) => r.Value).Take(2).ToList();
        if (near.Count == 1) return near[0];
        return near.Count == 0 ? patterns.FirstOrDefault((p) => p.Pattern.IsMatch(folded)).Rule : null;
    }

    /// <summary>Whether a rule's text has a <c>*</c> (any text).</summary>
    public static bool IsPattern(string? text) => (text ?? "").Contains('*');

    /// <summary>A rule text with <c>*</c> as a pattern over folded text: the parts between the stars in order, anything between them.</summary>
    public static Regex Pattern(string text) =>
        new("^" + string.Join(".*", text.Split('*').Select((part) => Regex.Escape(Fold(part)))) + "$", RegexOptions.CultureInvariant);

    private static Dictionary<string, BillLineRule> Exact(IEnumerable<BillLineRule> rules) =>
        rules.Where((r) => !IsPattern(r.Text) && Fold(r.Text).Length > 0).GroupBy((r) => Fold(r.Text)).ToDictionary((g) => g.Key, (g) => g.First());

    private static List<(Regex Pattern, BillLineRule Rule)> Patterns(IEnumerable<BillLineRule> rules) =>
        rules.Where((r) => IsPattern(r.Text) && Fold(r.Text.Replace("*", "")).Length > 0).Select((r) => (Pattern(r.Text), r)).ToList();

    /// <summary>An amount as printed (commas, and brackets for a negative).</summary>
    public static decimal? Amount(string token)
    {
        if (!AmountToken().IsMatch(token)) return null;
        var negative = token.StartsWith('(') || token.Contains('-');
        var digits = token.Replace(",", "").Replace("(", "").Replace(")", "").Replace("-", "");
        return decimal.TryParse(digits, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? (negative ? -v : v) : null;
    }

    /// <summary>The first dd/mm/yyyy date in the text.</summary>
    public static DateTime? Date(string? text)
    {
        var m = DateText().Match(text ?? "");
        if (!m.Success) return null;
        var (d, mo, y) = (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        return mo is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, mo) ? new DateTime(y, mo, d) : null;
    }

    /// <summary>The case number in a GL reference ("LZZ00000042-1-NAME" is ZZ00000042); a letter O among the digits is read as zero.</summary>
    public static string? CaseNo(string? glRef)
    {
        var m = CaseText().Match((glRef ?? "").ToUpperInvariant());
        return m.Success ? m.Value[..2] + m.Value[2..].Replace('O', '0') : null;
    }

    /// <summary>One printed line: the page's regions whose middles are level, left to right.</summary>
    public sealed record Line(int Page, List<OcrRegion> Regions)
    {
        /// <summary>The line's text.</summary>
        public string Text => string.Join(" ", Regions.Select((r) => r.T));
    }

    /// <summary>The page's regions as printed lines, top to bottom.</summary>
    public static List<Line> Lines(OcrPage page)
    {
        var lines = new List<(double Y, List<OcrRegion> Regions)>();
        foreach (var r in page.Regions.OrderBy((r) => r.Y + r.H / 2.0))
        {
            var middle = r.Y + r.H / 2.0;
            var last = lines.Count > 0 ? lines[^1] : default;
            if (last.Regions is not null && Math.Abs(last.Y - middle) < Math.Max(4, r.H * 0.5))
            {
                last.Regions.Add(r);
                lines[^1] = (last.Regions.Average((x) => x.Y + x.H / 2.0), last.Regions);
            }
            else lines.Add((middle, [r]));
        }
        return lines.Select((l) => new Line(page.Page, l.Regions.OrderBy((r) => r.X).ToList())).ToList();
    }

    /// <summary>Reads the bill.</summary>
    public static BillReading Read(OcrDocument document, BillRules rules)
    {
        var problems = new List<string>();
        var pages = document.Pages.Where((p) => p.Full).ToList();
        var lines = pages.SelectMany(Lines).ToList();
        var header = Header(lines, rules);

        var lineRules = Exact(rules.Lines.Where((r) => r.Kind == "line"));
        var linePatterns = Patterns(rules.Lines.Where((r) => r.Kind == "line"));
        var sectionRules = Exact(rules.Lines.Where((r) => r.Kind == "section"));
        var sectionPatterns = Patterns(rules.Lines.Where((r) => r.Kind == "section"));
        var totalKey = Fold(rules.Header.GrandTotal);
        var billLines = new List<BillLine>();
        var headings = new List<string>();
        BillLineRule? section = null;
        foreach (var line in lines)
        {
            var tokens = line.Regions.SelectMany((r) => r.T.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
            var amounts = tokens.Select(Amount).Where((a) => a is not null).Select((a) => a!.Value).ToArray();
            var text = string.Join(" ", tokens.Where((t) => Amount(t) is null)).Trim();
            var key = Fold(text);
            if (amounts.Length == 0)
            {
                if (Match(sectionRules, sectionPatterns, text) is { } heading) section = heading;
                if (key.Length > 0) headings.Add(text);
                continue;
            }
            if (totalKey.Length > 0 && key.Contains(totalKey, StringComparison.Ordinal)) continue;
            var (net, problem) = Net(amounts, rules.Columns);
            var rule = Match(lineRules, linePatterns, text);
            var field = rule is not null ? NullIfEmpty(rule.Field) : NullIfEmpty(section?.Field);
            var how = rule is not null ? "line" : section is not null && field is not null ? "section" : null;
            billLines.Add(new BillLine(line.Page, text, section?.Text, amounts, net, field, how, problem));
        }

        var amountsByField = new Dictionary<string, decimal>();
        foreach (var l in billLines.Where((l) => l.Field is not null && l.Net is not null))
            amountsByField[l.Field!] = amountsByField.GetValueOrDefault(l.Field!) + l.Net!.Value;
        var supplies = amountsByField.Where((a) => SupplyFields.Contains(a.Key)).Sum((a) => a.Value);
        if (amountsByField.Keys.Any(SupplyFields.Contains)) amountsByField[Services] = amountsByField.GetValueOrDefault(Services) + supplies;
        var linesTotal = billLines.Where((l) => l.Field is not null).Sum((l) => l.Net ?? 0m);

        if (pages.Count == 0) problems.Add(string.IsNullOrWhiteSpace(rules.PageMarker) ? "No page was read." : $"No page has \"{rules.PageMarker}\" near its top.");
        if (header.BillNo is null && !string.IsNullOrWhiteSpace(rules.Header.BillNo)) problems.Add($"The bill number (\"{rules.Header.BillNo}\") was not found.");
        if (header.GrandTotal is null) problems.Add(string.IsNullOrWhiteSpace(rules.Header.GrandTotal) ? "The template names no grand total line." : $"The grand total (\"{rules.Header.GrandTotal}\") was not found.");
        else if (Math.Abs(linesTotal - header.GrandTotal.Value) > 0.005m)
            problems.Add($"The lines used add up to {linesTotal:N2}; the bill's total is {header.GrandTotal:N2} (difference {header.GrandTotal - linesTotal:N2}).");
        foreach (var l in billLines.Where((l) => l.Problem is not null && l.Field is not null)) problems.Add($"Page {l.Page}, {l.Text}: {l.Problem}");
        return new BillReading(header, billLines, headings, amountsByField, linesTotal, pages.Select((p) => p.Page).ToList(), problems);
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>The amount used from a line's amounts, and whether gross less discount plus tax is the net (a cent either way is the hospital's rounding).</summary>
    public static (decimal? Net, string? Problem) Net(decimal[] amounts, IReadOnlyList<string> columns)
    {
        if (amounts.Length == 0) return (null, null);
        var netIndex = columns.ToList().IndexOf("net");
        if (amounts.Length < columns.Count || netIndex < 0) return (amounts[^1], null);
        var row = amounts[^columns.Count..];
        decimal? Role(string role) => columns.ToList().IndexOf(role) is var i and >= 0 ? row[i] : null;
        var net = row[netIndex];
        if (Role("gross") is { } gross)
        {
            var expected = gross - (Role("discount") ?? 0m) + (Role("tax") ?? 0m);
            if (Math.Abs(expected - net) > 0.011m) return (net, $"gross {gross:N2} less discount plus tax is {expected:N2}, but the line says {net:N2}.");
        }
        return (net, null);
    }

    private static BillHeader Header(List<Line> lines, BillRules rules)
    {
        var h = rules.Header;
        var glRef = Text(lines, h.GlRef, (v) => CaseNo(v) is not null);
        return new BillHeader(Text(lines, h.BillNo), DateAfter(lines, h.BillDate), glRef, CaseNo(glRef), DateAfter(lines, h.Admitted), DateAfter(lines, h.Discharged), Total(lines, rules));
    }

    /// <summary>
    /// What follows a label on each line that has it, top to bottom: the rest of the region that holds it, and the regions to its right. A label can be printed more than once
    /// (a title "INVOICE" above "Invoice : 716581"): the value is taken from the first place that has one.
    /// </summary>
    private static IEnumerable<(string Remainder, List<string> Following)> After(List<Line> lines, string? label)
    {
        var want = Fold(label);
        if (want.Length == 0) yield break;
        foreach (var line in lines)
        {
            var regions = line.Regions;
            var found = false;
            for (var i = 0; i < regions.Count && !found; i++)
            {
                var acc = "";
                for (var j = i; j < Math.Min(regions.Count, i + 3); j++)
                {
                    acc = j == i ? regions[j].T : acc + " " + regions[j].T;
                    if (!Fold(acc).Contains(want, StringComparison.Ordinal)) continue;
                    found = true;
                    yield return (Rest(acc, label!), regions.Skip(j + 1).Select((r) => r.T).ToList());
                    break;
                }
            }
        }
    }

    /// <summary>What follows the label inside the text that holds it (found as <see cref="Fold"/> finds it, so spaces, punctuation and OCR slips in the label do not matter).</summary>
    private static string Rest(string text, string label)
    {
        var want = Fold(label);
        var chars = new List<(char C, int At)>();
        for (var k = 0; k < text.Length; k++)
            if (char.IsLetterOrDigit(text[k])) chars.Add((Fold(text[k].ToString())[0], k));
        var at = new string(chars.Select((c) => c.C).ToArray()).IndexOf(want, StringComparison.Ordinal);
        return at < 0 ? "" : text[(chars[at + want.Length - 1].At + 1)..];
    }

    private static string Clean(string s) => s.TrimStart(' ', ':', '：', ';', '-', '.', '/', '|').Trim();

    /// <summary>
    /// A text value: the rest of the label's region when it holds one, else the first region to its right; a single character is passed over (OCR reads a colon as "2" or "8").
    /// With <paramref name="prefer"/>, the first that it accepts wins.
    /// </summary>
    private static string? Text(List<Line> lines, string? label, Func<string, bool>? prefer = null)
    {
        foreach (var after in After(lines, label))
        {
            var values = new[] { after.Remainder }.Concat(after.Following).Select(Clean).Where((v) => Key(v).Length > 1).ToList();
            var value = (prefer is null ? null : values.FirstOrDefault(prefer)) ?? values.FirstOrDefault();
            if (value is not null) return value;
        }
        return null;
    }

    /// <summary>Everything after the label on each line that has it, as one text.</summary>
    private static IEnumerable<string> Joined(List<Line> lines, string? label) =>
        After(lines, label).Select((after) => (after.Remainder + " " + string.Join(" ", after.Following)).Trim());

    /// <summary>The first date after the label.</summary>
    private static DateTime? DateAfter(List<Line> lines, string? label) => Joined(lines, label).Select(Date).FirstOrDefault((d) => d is not null);

    private static decimal? Total(List<Line> lines, BillRules rules)
    {
        foreach (var after in Joined(lines, rules.Header.GrandTotal))
        {
            var amounts = after.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Amount).Where((a) => a is not null).Select((a) => a!.Value).ToArray();
            if (Net(amounts, rules.Columns).Net is { } total) return total;
        }
        return null;
    }
}
