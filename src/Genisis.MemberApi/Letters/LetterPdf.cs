using System.Globalization;
using Genisis.Api.LeafletCard;
using Genisis.MemberApi.Common;
using Genisis.MemberApi.Portal;
using Microsoft.Extensions.Options;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace Genisis.MemberApi.Letters;

/// <summary>Draws the member's copy of an issued guarantee letter. It repeats what HIS holds and is marked as a copy: the letter the hospital acts on is the one the staff send.</summary>
public sealed class LetterPdf(IOptions<PortalOptions> options)
{
    private static readonly object FontGate = new();

    /// <summary>The PDF of an approved letter.</summary>
    public byte[] Render(LetterDetail detail, Policy policy)
    {
        UseFonts();
        var letter = detail.Letter;
        var portal = options.Value;
        var document = new Document { Info = { Title = $"Guarantee letter {letter.LetterNo}", Author = portal.BrandName } };
        document.Styles[StyleNames.Normal]!.Font.Name = "Arial";
        document.Styles[StyleNames.Normal]!.Font.Size = 10.5;
        var section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromCentimeter(2.2);
        section.PageSetup.TopMargin = Unit.FromCentimeter(2);

        var head = section.AddTable();
        head.AddColumn(Unit.FromCentimeter(9.6));
        head.AddColumn(Unit.FromCentimeter(7)).Format.Alignment = ParagraphAlignment.Right;
        var top = head.AddRow();
        top.Borders.Bottom.Width = 1.5;
        top.BottomPadding = 6;
        var brand = top.Cells[0].AddParagraph(portal.BrandName);
        brand.Format.Font.Size = 15;
        brand.Format.Font.Bold = true;
        top.Cells[1].AddParagraph($"Letter {letter.LetterNo}").Format.Font.Bold = true;
        top.Cells[1].AddParagraph($"Issued {Date(letter.IssuedOn)}");

        var title = section.AddParagraph("Letter of guarantee: member copy");
        title.Format.Font.Size = 16;
        title.Format.Font.Bold = true;
        title.Format.SpaceBefore = 18;
        title.Format.SpaceAfter = 6;
        var intro = section.AddParagraph($"This is your copy of the guarantee letter issued to {letter.Hospital ?? "the hospital"}. The hospital works from the letter we send it. If the two differ, the hospital’s letter applies.");
        intro.Format.SpaceAfter = 12;

        var table = section.AddTable();
        table.Borders.Bottom.Width = 0.5;
        table.Borders.Bottom.Color = Colors.LightGray;
        table.TopPadding = table.BottomPadding = 4;
        table.AddColumn(Unit.FromCentimeter(5.2)).Format.Font.Color = Colors.DimGray;
        table.AddColumn(Unit.FromCentimeter(11.4));
        foreach (var (label, value) in Lines(detail, policy, portal.Currency))
        {
            var row = table.AddRow();
            row.Cells[0].AddParagraph(label);
            row.Cells[1].AddParagraph(value).Format.Font.Bold = label is "Patient" or "Guaranteed up to";
        }

        var notes = section.AddParagraph("Your plan’s terms and limits apply. Co-payments, personal and non-medical items, and anything above the guaranteed amount without a further approval are yours to pay at discharge.");
        notes.Format.SpaceBefore = 14;
        var help = string.Join(" or ", new[] { portal.SupportPhone, portal.SupportEmail }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (help.Length > 0) section.AddParagraph($"Questions? Contact us on {help}.").Format.SpaceBefore = 6;

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    /// <summary>The facts of the letter; what is not known is left out, not guessed.</summary>
    internal static IEnumerable<(string Label, string Value)> Lines(LetterDetail detail, Policy policy, string currency)
    {
        var letter = detail.Letter;
        yield return ("Patient", letter.Patient ?? "");
        yield return ("Member ID", $"{policy.MemberNo}-{letter.CoverId}");
        if (letter.DateOfBirth is not null) yield return ("Date of birth", Date(letter.DateOfBirth));
        if (letter.CoverId != "00")
        {
            if (letter.Relationship is not null) yield return ("Relationship", letter.Relationship);
            yield return ("Principal member", policy.Name ?? "");
        }

        yield return ("Policy", policy.PolicyNo ?? "");
        if (policy.PlanName is not null) yield return ("Plan", policy.PlanName);
        if (policy.Payor is not null) yield return ("Insurer", policy.Payor);
        yield return ("Hospital", letter.Hospital ?? "");
        if (letter.AdmissionDate is not null) yield return ("Admission", Date(letter.AdmissionDate) + (letter.Nights is { } n ? $", about {n} {(n == 1 ? "night" : "nights")}" : ""));
        if (letter.Reason is not null) yield return ("Reason given", letter.Reason);
        if (letter.Doctor is not null) yield return ("Treating doctor", letter.Doctor);
        if (policy.RoomType is not null) yield return ("Room entitlement", policy.RoomType);
        if (letter.Purpose is not null) yield return ("Letter for", letter.Purpose);
        yield return ("Guaranteed up to", letter.Amount is { } amount ? $"{currency} {amount.ToString("N2", CultureInfo.InvariantCulture)}" : "As stated in the hospital’s letter");
        if (detail.ValidUntil is { } until) yield return ("Valid for admission", $"{Date(letter.AdmissionDate)} to {until.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}");
    }

    private static string Date(DateTime? date) => date?.ToString("d MMM yyyy", CultureInfo.InvariantCulture) ?? "";

    private static void UseFonts()
    {
        lock (FontGate)
        {
            if (OperatingSystem.IsWindows()) GlobalFontSettings.UseWindowsFontsUnderWindows = true;
            else GlobalFontSettings.FontResolver ??= new PdfFontResolver();
        }
    }
}
