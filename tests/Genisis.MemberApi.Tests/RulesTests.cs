using Genisis.MemberApi.Common;
using Genisis.MemberApi.Letters;
using Genisis.MemberApi.Portal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Genisis.MemberApi.Tests;

/// <summary>The rules that need neither a server nor a database.</summary>
public class RulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);

    private static LetterRequest Good => new() { CoverId = "01", HospitalCode = "H002", AdmissionType = "Planned", AdmissionDate = Today, Nights = 0, Reason = "Knee arthroscopy", Estimate = 4200 };

    [Fact]
    public void A_complete_request_has_no_errors_and_an_empty_one_names_every_field()
    {
        Assert.Empty(Good.Errors(Today));
        Assert.Empty((Good with { AdmissionDate = Today.AddDays(90), Nights = 60 }).Errors(Today));
        Assert.Equal(["admissionDate", "admissionType", "coverId", "estimate", "hospitalCode", "nights", "reason"], new LetterRequest().Errors(Today).Keys.Order());
    }

    [Fact]
    public void Each_rule_is_checked()
    {
        void Wrong(string field, LetterRequest request) => Assert.Equal([field], request.Errors(Today).Keys);
        Wrong("admissionDate", Good with { AdmissionDate = Today.AddDays(-1) });
        Wrong("admissionDate", Good with { AdmissionDate = Today.AddDays(91) });
        Wrong("nights", Good with { Nights = 61 });
        Wrong("nights", Good with { Nights = -1 });
        Wrong("reason", Good with { Reason = " abc  " });
        Wrong("reason", Good with { Reason = new string('x', 501) });
        Wrong("estimate", Good with { Estimate = 0 });
        Wrong("admissionType", Good with { AdmissionType = "Emergency" });
        Wrong("phone", Good with { Phone = new string('1', 31) });
    }

    [Theory]
    [InlineData("%PDF-1.7", "application/pdf")]
    [InlineData("<html>", null)]
    [InlineData("", null)]
    [InlineData("MZ", null)]
    public void A_document_is_known_by_its_content(string content, string? type) => Assert.Equal(type, DocumentFile.ContentType(System.Text.Encoding.ASCII.GetBytes(content)));

    [Fact]
    public void Images_are_known_by_their_first_bytes()
    {
        Assert.Equal("image/jpeg", DocumentFile.ContentType([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.Equal("image/png", DocumentFile.ContentType([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]));
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd.pdf")]
    [InlineData("C:\\x\\Quote (1).html", "Quote (1).pdf")]
    [InlineData("a\r\nb<script>.pdf", "abscript.pdf")]
    [InlineData("..", "document.pdf")]
    [InlineData(null, "document.pdf")]
    public void A_file_name_is_made_safe(string? name, string safe) => Assert.Equal(safe, DocumentFile.SafeName(name, "application/pdf"));

    private static readonly Policy Policy = new() { MemberNo = "ZZ1", PolicyNo = "P1", Name = "ALEX MORGAN", PlanName = "Silver Plus" };

    [Fact]
    public void The_letter_copy_says_only_what_is_known()
    {
        var detail = new LetterDetail(new Letter { LetterNo = "LZZ1-1", CoverId = "01", Patient = "PRIYA MORGAN", Hospital = "H", Status = "Approved" }, [], []);
        var lines = LetterPdf.Lines(detail, Policy, "MYR").ToDictionary(l => l.Label, l => l.Value);
        Assert.Equal("As stated in the hospital’s letter", lines["Guaranteed up to"]);
        Assert.Equal("ZZ1-01", lines["Member ID"]);
        Assert.Equal("ALEX MORGAN", lines["Principal member"]);
        Assert.DoesNotContain("Valid for admission", lines.Keys);
        Assert.DoesNotContain("Admission", lines.Keys);

        var full = detail with { Letter = detail.Letter with { Amount = 4200.5m, AdmissionDate = new DateTime(2027, 1, 8), Nights = 1 }, ValidUntil = new DateOnly(2027, 1, 22) };
        lines = LetterPdf.Lines(full, Policy, "MYR").ToDictionary(l => l.Label, l => l.Value);
        Assert.Equal(("MYR 4,200.50", "8 Jan 2027, about 1 night", "8 Jan 2027 to 22 Jan 2027"), (lines["Guaranteed up to"], lines["Admission"], lines["Valid for admission"]));
    }

    [Fact]
    public void The_letter_copy_is_a_pdf()
    {
        var pdf = new LetterPdf(Options.Create(new PortalOptions { BrandName = "Test" })).Render(new LetterDetail(new Letter { LetterNo = "L1", CoverId = "00", Patient = "A" }, [], []), Policy);
        Assert.Equal("application/pdf", DocumentFile.ContentType(pdf));
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Today_is_the_members_day_not_the_servers()
    {
        var clock = new BusinessClock(new Clock(new DateTimeOffset(2026, 12, 27, 17, 0, 0, TimeSpan.Zero)), Options.Create(new PortalOptions()));
        Assert.Equal(new DateOnly(2026, 12, 28), clock.Today);
    }

    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public void A_server_with_missing_or_development_settings_does_not_start()
    {
        static IConfiguration Settings(params (string Key, string Value)[] values) => new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value)).Build();
        var error = Assert.Throws<InvalidOperationException>(() => StartupChecks.Validate(Settings(), new Host("Production")));
        foreach (var name in new[] { "Auth:JwtKey", "ConnectionStrings:MainDb", "Email:Host" }) Assert.Contains(name, error.Message);

        var development = Settings(("Auth:JwtKey", "development-only-key-never-use-this-in-production"), ("ConnectionStrings:MainDb", "x"));
        StartupChecks.Validate(development, new Host("Development"));
        Assert.Contains("development key", Assert.Throws<InvalidOperationException>(() => StartupChecks.Validate(development, new Host("Production"))).Message);
    }
}
