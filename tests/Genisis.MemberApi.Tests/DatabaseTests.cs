using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Genisis.MemberApi.Auth;
using Genisis.MemberApi.Letters;
using Genisis.MemberApi.Portal;
using Microsoft.Data.SqlClient;

namespace Genisis.MemberApi.Tests;

/// <summary>Runs only when MEMBER_TEST_DB (the portal's login) and MEMBER_TEST_ADMIN (an administrator) point at the development databases of tools/member-portal-dev.</summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(DatabaseTests.Login) || string.IsNullOrEmpty(DatabaseTests.Admin)) Skip = "MEMBER_TEST_DB and MEMBER_TEST_ADMIN are not set.";
    }
}

/// <summary>The whole way from HTTP to SQL Server, as the restricted login, on fictional data. Never point it at real databases: it writes and deletes requests.</summary>
public class DatabaseTests
{
    internal static readonly string? Login = Environment.GetEnvironmentVariable("MEMBER_TEST_DB");
    internal static readonly string? Admin = Environment.GetEnvironmentVariable("MEMBER_TEST_ADMIN");
    private const string Alex = "ZZ2600204518", Jordan = "YY2600000777";

    private static async Task<T> AdminAsync<T>(Func<SqlConnection, Task<T>> work)
    {
        await using var connection = new SqlConnection(Admin);
        await connection.OpenAsync();
        if (await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.MBM") > 10) throw new InvalidOperationException("This is not the development database.");
        return await work(connection);
    }

    private static Task ResetAsync() => AdminAsync(c => c.ExecuteAsync("""
        DELETE memberportal.LetterRequestDocument; DELETE memberportal.LetterRequestEvent; DELETE memberportal.LetterRequest; DELETE memberportal.LoginCode; DELETE memberportal.RefreshToken;
        DELETE HISMaintenance.dbo.CASLG WHERE CASENo = N'ZZ00000602';
        """));

    private static object Request(int days = 10, string cover = "01", string hospital = "H002") =>
        new { coverId = cover, hospitalCode = hospital, admissionType = "Planned", admissionDate = DateTime.UtcNow.AddHours(8).AddDays(days).ToString("yyyy-MM-dd"), nights = 2, reason = "Knee arthroscopy", estimate = 4200.55m };

    [DatabaseFact]
    public async Task Signing_in_refreshing_and_the_limits()
    {
        await ResetAsync();
        using var factory = new PortalFactory(database: Login);
        var app = factory.Client(kind: "app");
        async Task<Guid> Start(string member, string born) => (await (await app.PostAsJsonAsync("/api/auth/start", new { memberNo = member, dateOfBirth = born })).Content.ReadFromJsonAsync<StartResult>())!.ChallengeId;
        Task<HttpResponseMessage> Verify(Guid id, string code) => app.PostAsJsonAsync("/api/auth/verify", new { challengeId = id, code });

        await Start(Alex, "1986-03-15");
        await Start("ZZ2600000900", "1990-01-01"); // deleted membership
        Assert.Null(await factory.Outbox.NextAsync(300));

        // five wrong tries end a code, even for the right one
        var first = await Start(Alex, "1986-03-14");
        var sent = await factory.Outbox.NextAsync();
        Assert.Equal("alex.morgan@example.com", sent!.Contact.Email);
        var wrong = sent.Code == "000000" ? "000001" : "000000";
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.Unauthorized, (await Verify(first, wrong)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Verify(first, sent.Code)).StatusCode);

        // a good code works once
        var second = await Start(Alex, "1986-03-14");
        sent = await factory.Outbox.NextAsync();
        var signedIn = await Verify(second, sent!.Code);
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Verify(second, sent.Code)).StatusCode);

        // three codes a quarter of an hour
        await Start(Alex, "1986-03-14");
        Assert.NotNull(await factory.Outbox.NextAsync());
        await Start(Alex, "1986-03-14");
        Assert.Null(await factory.Outbox.NextAsync(300));

        async Task<(HttpStatusCode Status, string? Token)> Refresh(string token)
        {
            var answer = await app.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = token });
            return (answer.StatusCode, answer.IsSuccessStatusCode ? (await answer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString() : null);
        }

        var token0 = (await signedIn.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString()!;
        var token1 = (await Refresh(token0)).Token!;
        Assert.Equal(HttpStatusCode.OK, (await Refresh(token0)).Status); // within the grace: a lost answer
        // an old token used later means it was copied: the whole session ends
        await AdminAsync(c => c.ExecuteAsync("UPDATE memberportal.RefreshToken SET ReplacedUtc = DATEADD(minute, -5, ReplacedUtc) WHERE ReplacedUtc IS NOT NULL"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(token0)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(token1)).Status);
    }

    [DatabaseFact]
    public async Task The_family_the_limits_and_the_claims_are_read_as_HIS_has_them()
    {
        using var factory = new PortalFactory(database: Login);
        var client = factory.Client(Alex);
        var me = await client.GetFromJsonAsync<Overview>("/api/me");
        Assert.Equal(("Silver Plus", "Active", true), (me!.Policy.PlanName, me.Policy.State, me.Policy.PanelOnly));
        Assert.Equal([("00", "Active", 58900m), ("01", "Active", 43600m), ("02", "Active", 46400m), ("03", "Active", 50000m), ("04", "Ended", 50000m)], me.People.Select(p => (p.CoverId, p.State, p.LimitLeft!.Value)));
        Assert.Equal(8, (await client.GetFromJsonAsync<List<Benefit>>("/api/me/benefits"))!.Count);
        Assert.Equal(["H001", "H002", "H003", "H004"], (await client.GetFromJsonAsync<List<Hospital>>("/api/me/hospitals"))!.Select(h => h.Code).Order());
        Assert.Contains("H005", (await factory.Client(Jordan).GetFromJsonAsync<List<Hospital>>("/api/me/hospitals"))!.Select(h => h.Code)); // this insurer does not check the panel

        var claims = (await client.GetFromJsonAsync<List<Claim>>("/api/claims"))!.ToDictionary(c => c.ClaimNo, c => c);
        Assert.Equal(("InfoNeeded", "InReview", "Paid", "Approved", "Rejected"), (claims["ZZ00000602"].Status, claims["ZZ00000533"].Status, claims["ZZ00000418"].Status, claims["ZZ00000377"].Status, claims["ZZ00000198"].Status));
        Assert.DoesNotContain("ZZ00000999", claims.Keys); // deleted case
        Assert.Null(claims["ZZ00000533"].Billed); // its worksheet is still open
        Assert.Equal((1100m, 1100m), (claims["ZZ00000377"].Billed, claims["ZZ00000377"].Approved)); // the open second version is not counted
        Assert.Equal((3900m, 3600m), (claims["ZZ00000077"].Billed, claims["ZZ00000077"].Approved)); // two versions added up, the void one left out
        var detail = await client.GetFromJsonAsync<ClaimDetail>("/api/claims/ZZ00000077");
        Assert.Equal((3900m, 3600m), (detail!.Items.Sum(i => i.Billed), detail.Items.Sum(i => i.Approved)));
    }

    [DatabaseFact]
    public async Task One_member_never_reaches_another()
    {
        await ResetAsync();
        using var factory = new PortalFactory(database: Login);
        var alex = factory.Client(Alex);
        var jordan = factory.Client(Jordan);
        var reference = (await (await alex.PostAsJsonAsync("/api/letters", Request())).Content.ReadFromJsonAsync<LetterCreated>())!.Ref;
        foreach (var path in new[] { "claims/ZZ00000418", $"letters/{reference}", "letters/LZZ00000700-1", "letters/LZZ00000700-1/pdf" })
        {
            Assert.NotEqual(HttpStatusCode.NotFound, (await alex.GetAsync($"/api/{path}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await jordan.GetAsync($"/api/{path}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await jordan.PostAsJsonAsync($"/api/letters/{reference}/reply", new { note = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await jordan.PostAsync($"/api/letters/{reference}/documents", new MultipartFormDataContent { { new ByteArrayContent("%PDF-1.4"u8.ToArray()), "file", "a.pdf" } })).StatusCode);
        Assert.All((await jordan.GetFromJsonAsync<List<Claim>>("/api/claims"))!, c => Assert.StartsWith("YY", c.ClaimNo));
        Assert.All((await jordan.GetFromJsonAsync<List<LetterRow>>("/api/letters"))!, l => Assert.StartsWith("LYY", l.Ref));
    }

    [DatabaseFact]
    public async Task A_request_goes_to_the_staff_and_comes_back_approved()
    {
        await ResetAsync();
        using var factory = new PortalFactory(database: Login);
        var client = factory.Client(Alex);
        async Task<int> Send(object request) => (int)(await client.PostAsJsonAsync("/api/letters", request)).StatusCode;
        var reference = (await (await client.PostAsJsonAsync("/api/letters", Request())).Content.ReadFromJsonAsync<LetterCreated>())!.Ref;
        Assert.Equal((409, 400, 400, 201), (await Send(Request()), await Send(Request(cover: "04")), await Send(Request(hospital: "H005")), await Send(Request(days: 11))));
        async Task<Letter> Now() => (await client.GetFromJsonAsync<LetterDetail>($"/api/letters/{reference}"))!.Letter;
        Task<int> Staff(string sql) => AdminAsync(c => c.ExecuteScalarAsync<int>(sql, new { reference }));

        Assert.Equal(("Submitted", 4200.55m), ((await Now()).Status, (await Now()).Estimate));
        Assert.Equal(0, await Staff("EXEC genisis.MemberLetter_SetStatus @reference, 'I', N'Please add the quote.', N'STAFF1'"));
        Assert.Equal("Please add the quote.", (await client.GetFromJsonAsync<List<LetterRow>>("/api/letters"))!.Single(l => l.Ref == reference).Note);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"/api/letters/{reference}/reply", new { note = "Attached" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/letters/{reference}/reply", new { note = "Again" })).StatusCode);
        Assert.Equal(4, await Staff("EXEC genisis.MemberLetter_LinkCase @reference, N'YY00000501', N'STAFF1'")); // another member's case
        Assert.Equal(0, await Staff("EXEC genisis.MemberLetter_LinkCase @reference, N'ZZ00000602', N'STAFF1'"));
        Assert.Equal("UnderReview", (await Now()).Status);

        await Staff("INSERT HISMaintenance.dbo.CASLG (CASENo, LGNo, LGDate, LGAmt, LGStatus, LGPurpose) VALUES (N'ZZ00000602', 1, GETDATE(), 4000, 'L', N'Admission')");
        var letter = await Now();
        Assert.Equal(("Approved", "LZZ00000602-1", 4000m), (letter.Status, letter.LetterNo, letter.Amount));
        var history = await (await client.GetAsync($"/api/letters/{reference}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("STAFF1", history);
        Assert.Equal(1, (await client.GetFromJsonAsync<List<LetterRow>>("/api/letters"))!.Count(l => l.LetterNo == "LZZ00000602-1")); // not listed twice
        Assert.Equal(2, await Staff("EXEC genisis.MemberLetter_SetStatus @reference, 'D', N'no', N'STAFF1'")); // too late to decline
        await ResetAsync();
    }

    [DatabaseFact]
    public async Task The_portals_login_can_run_its_procedures_and_nothing_else()
    {
        await using var connection = new SqlConnection(Login);
        foreach (var sql in new[] { "SELECT COUNT(*) FROM dbo.MBM", "SELECT COUNT(*) FROM memberportal.LoginCode", "SELECT COUNT(*) FROM memberportal.LetterRequestDocument", "EXEC genisis.MemberLetter_List", "UPDATE dbo.MBM SET MBMName = MBMName", "UPDATE HISWorkSheet.dbo.Claim SET CLMFinalApprove = 0", "CREATE TABLE dbo.X (a int)" })
            await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(sql));
    }
}
