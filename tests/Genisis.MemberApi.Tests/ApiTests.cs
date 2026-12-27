using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Genisis.MemberApi.Auth;
using Genisis.MemberApi.Letters;
using Genisis.MemberApi.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Genisis.MemberApi.Tests;

/// <summary>The HTTP behaviour, against stores in memory.</summary>
public class ApiTests
{
    private const string Member = "ZZ2600204518";

    private sealed class FakeAuthStore : IAuthStore
    {
        private readonly Dictionary<Guid, byte[]> _codes = [];
        private readonly Dictionary<string, MemberSession> _sessions = [];

        public Task<CodeContact?> StartAsync(Guid challengeId, string memberNo, DateOnly dateOfBirth, byte[] codeHash, int minutes, string? clientIp)
        {
            if (memberNo != Member || dateOfBirth != new DateOnly(1986, 3, 14)) return Task.FromResult<CodeContact?>(null);
            _codes[challengeId] = codeHash;
            return Task.FromResult<CodeContact?>(new CodeContact { MemberNo = Member, Email = "a@example.com" });
        }

        public Task<string?> VerifyAsync(Guid challengeId, byte[] codeHash) => Task.FromResult(_codes.Remove(challengeId, out var hash) && hash.SequenceEqual(codeHash) ? Member : null);

        public Task OpenSessionAsync(string memberNo, byte[] tokenHash, string client, DateTime expiresUtc)
        {
            _sessions[Convert.ToHexString(tokenHash)] = new MemberSession { MemberNo = memberNo, Client = client, ExpiresUtc = expiresUtc };
            return Task.CompletedTask;
        }

        public Task<MemberSession?> RefreshAsync(byte[] tokenHash, byte[] newHash)
        {
            if (!_sessions.Remove(Convert.ToHexString(tokenHash), out var session)) return Task.FromResult<MemberSession?>(null);
            _sessions[Convert.ToHexString(newHash)] = session;
            return Task.FromResult<MemberSession?>(session);
        }

        public Task SignOutAsync(byte[] tokenHash)
        {
            _sessions.Remove(Convert.ToHexString(tokenHash));
            return Task.CompletedTask;
        }
    }

    /// <summary>Notes which member each call is for.</summary>
    private sealed class FakePortalStore : IPortalStore
    {
        public List<string> Members { get; } = [];
        public int CreateResult { get; set; }
        public string Status { get; set; } = "Approved";
        public (string Name, string Type)? Document { get; private set; }

        private Task<T> For<T>(string member, T value)
        {
            Members.Add(member);
            return Task.FromResult(value);
        }

        public Task<(Policy Policy, IReadOnlyList<Person> People)?> OverviewAsync(string memberNo, DateOnly today) => For<(Policy, IReadOnlyList<Person>)?>(memberNo, (new Policy { MemberNo = memberNo }, []));
        public Task<IReadOnlyList<Benefit>> BenefitsAsync(string memberNo, DateOnly today) => For<IReadOnlyList<Benefit>>(memberNo, []);
        public Task<IReadOnlyList<Hospital>> HospitalsAsync(string memberNo, DateOnly today) => For<IReadOnlyList<Hospital>>(memberNo, []);
        public Task<IReadOnlyList<Claim>> ClaimsAsync(string memberNo) => For<IReadOnlyList<Claim>>(memberNo, []);
        public Task<ClaimDetail?> ClaimAsync(string memberNo, string claimNo) => For<ClaimDetail?>(memberNo, null);
        public Task<IReadOnlyList<LetterRow>> LettersAsync(string memberNo, DateOnly today) => For<IReadOnlyList<LetterRow>>(memberNo, []);
        public Task<LetterDetail?> LetterAsync(string memberNo, DateOnly today, string reference) =>
            For<LetterDetail?>(memberNo, reference == "GLR-0000001" ? new LetterDetail(new Letter { Ref = reference, LetterNo = "LZZ1-1", Status = Status, Patient = "A", CoverId = "00" }, [], []) : null);
        public Task<CreateOutcome> CreateLetterAsync(string memberNo, DateOnly today, LetterRequest request) => For(memberNo, new CreateOutcome { Result = CreateResult, Ref = CreateResult == 0 ? "GLR-0000001" : null });
        public Task<int> AddDocumentAsync(string memberNo, DateOnly today, string reference, string fileName, string contentType, byte[] content)
        {
            Document = (fileName, contentType);
            return For(memberNo, 0);
        }
        public Task<int> ReplyAsync(string memberNo, string reference, string note) => For(memberNo, 0);
    }

    private static PortalFactory Factory(FakePortalStore? portal = null, int signInsPerMinute = 1000) =>
        new(s => s.AddSingleton<IAuthStore>(new FakeAuthStore()).AddSingleton<IPortalStore>(portal ?? new FakePortalStore()), signInsPerMinute: signInsPerMinute);

    private static async Task<(HttpResponseMessage Answer, JsonElement Body)> SignInAsync(PortalFactory factory, HttpClient client)
    {
        var start = await (await client.PostAsJsonAsync("/api/auth/start", new { memberNo = " zz2600204518 ", dateOfBirth = "1986-03-14" })).Content.ReadFromJsonAsync<StartResult>();
        var sent = await factory.Outbox.NextAsync();
        var answer = await client.PostAsJsonAsync("/api/auth/verify", new { challengeId = start!.ChallengeId, code = sent!.Code });
        return (answer, await answer.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task A_browser_gets_a_cookie_scripts_cannot_read_and_stays_signed_in_with_it()
    {
        using var factory = Factory();
        var client = factory.Client();
        var (answer, body) = await SignInAsync(factory, client);
        var cookie = Assert.Single(answer.Headers.GetValues("Set-Cookie"));
        foreach (var part in new[] { "httponly", "secure", "samesite=strict", "path=/api/auth" }) Assert.Contains(part, cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("refreshToken").ValueKind);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/sign-out", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task The_app_gets_its_refresh_token_in_the_answer_and_no_cookie()
    {
        using var factory = Factory();
        var client = factory.Client(kind: "app");
        var (answer, body) = await SignInAsync(factory, client);
        Assert.False(answer.Headers.Contains("Set-Cookie"));
        var next = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = body.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "made-up" })).StatusCode);
    }

    [Fact]
    public async Task Without_the_client_header_the_cookie_is_not_used()
    {
        using var factory = Factory();
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.Client(kind: null).PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.Client(kind: "other").PostAsync("/api/auth/sign-out", null)).StatusCode);
    }

    [Fact]
    public async Task Wrong_details_get_the_same_answer_and_no_code()
    {
        using var factory = Factory();
        var client = factory.Client();
        foreach (var (member, born) in new[] { (Member, "1986-03-15"), ("NOBODY", "1986-03-14"), (new string('9', 200), "1986-03-14") })
        {
            var answer = await client.PostAsJsonAsync("/api/auth/start", new { memberNo = member, dateOfBirth = born });
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            var body = await answer.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(["challengeId", "expiresInMinutes"], body.EnumerateObject().Select(p => p.Name));
        }

        Assert.Null(await factory.Outbox.NextAsync(200));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/verify", new { challengeId = Guid.NewGuid(), code = "123456" })).StatusCode);
    }

    [Fact]
    public async Task Too_many_sign_ins_from_one_address_are_stopped()
    {
        using var factory = Factory(signInsPerMinute: 3);
        var client = factory.Client();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++) statuses.Add((await client.PostAsJsonAsync("/api/auth/start", new { memberNo = "X", dateOfBirth = "1986-03-14" })).StatusCode);
        Assert.Equal([200, 200, 200, 429, 429], statuses.Select(s => (int)s));
    }

    [Fact]
    public void Only_the_sign_in_the_settings_and_the_health_check_are_open_to_everyone()
    {
        using var factory = Factory();
        _ = factory.Client();
        var open = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>() is not null && e.Metadata.GetMetadata<IAllowAnonymous>() is not null).Select(e => e.RoutePattern.RawText!).Order();
        Assert.Equal(["api/auth/refresh", "api/auth/sign-out", "api/auth/start", "api/auth/verify", "api/config", "api/health"], open);
    }

    [Fact]
    public void Nothing_of_the_staff_api_is_in_this_host() =>
        Assert.DoesNotContain(typeof(Program).Assembly.GetReferencedAssemblies(), a => a.Name == "Genisis.Api");

    [Fact]
    public async Task Every_call_is_for_the_member_in_the_token_whatever_the_caller_adds()
    {
        var portal = new FakePortalStore();
        using var factory = Factory(portal);
        var client = factory.Client(Member);
        foreach (var path in new[] { "me", "me/benefits", "me/hospitals", "claims", "claims/X1", "letters", "letters/GLR-0000001", "letters/GLR-0000001/pdf" })
            await client.GetAsync($"/api/{path}?memberNo=OTHER");
        await client.PostAsJsonAsync("/api/letters", new { memberNo = "OTHER", coverId = "00", hospitalCode = "H1", admissionType = "Planned", admissionDate = DateTime.UtcNow.AddDays(9).ToString("yyyy-MM-dd"), nights = 1, reason = "Knee arthroscopy", estimate = 10 });
        await client.PostAsJsonAsync("/api/letters/GLR-0000001/reply", new { memberNo = "OTHER", note = "Here it is" });
        Assert.True(portal.Members.Count >= 10);
        Assert.All(portal.Members, m => Assert.Equal(Member, m));
    }

    [Fact]
    public async Task No_token_or_another_key_is_refused()
    {
        using var factory = Factory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.Client().GetAsync("/api/me")).StatusCode);
        var client = factory.Client();
        client.DefaultRequestHeaders.Authorization = new("Bearer", new TokenService(Microsoft.Extensions.Options.Options.Create(new Common.AuthOptions { JwtKey = "another-key-0123456789-0123456789-abcdef" }), TimeProvider.System).AccessToken(Member));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
    }

    [Theory]
    [InlineData(1, 400)]
    [InlineData(2, 400)]
    [InlineData(3, 409)]
    [InlineData(4, 409)]
    [InlineData(5, 400)]
    public async Task What_the_database_refuses_is_explained(int result, int status)
    {
        using var factory = Factory(new FakePortalStore { CreateResult = result });
        var answer = await factory.Client(Member).PostAsJsonAsync("/api/letters", new { coverId = "00", hospitalCode = "H1", admissionType = "Planned", admissionDate = DateTime.UtcNow.AddDays(9).ToString("yyyy-MM-dd"), nights = 1, reason = "Knee arthroscopy", estimate = 10 });
        Assert.Equal(status, (int)answer.StatusCode);
    }

    [Fact]
    public async Task Only_an_issued_letter_can_be_downloaded()
    {
        var portal = new FakePortalStore();
        using var factory = Factory(portal);
        var client = factory.Client(Member);
        var pdf = await client.GetAsync("/api/letters/GLR-0000001/pdf");
        Assert.Equal(("application/pdf", "no-store"), (pdf.Content.Headers.ContentType?.MediaType, pdf.Headers.CacheControl?.ToString()));
        portal.Status = "UnderReview";
        Assert.Equal(HttpStatusCode.Conflict, (await client.GetAsync("/api/letters/GLR-0000001/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/letters/LOTHER-1/pdf")).StatusCode);
    }

    [Fact]
    public async Task A_document_is_checked_by_content_and_size()
    {
        var portal = new FakePortalStore();
        using var factory = Factory(portal);
        var client = factory.Client(Member);
        Task<HttpResponseMessage> Send(byte[] content, string name) => client.PostAsync("/api/letters/GLR-0000001/documents", new MultipartFormDataContent { { new ByteArrayContent(content), "file", name } });
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("<html>"u8.ToArray(), "quote.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send([.. "%PDF-"u8, .. new byte[5 * 1024 * 1024]], "big.pdf")).StatusCode);
        Assert.Null(portal.Document);
        Assert.Equal(HttpStatusCode.NoContent, (await Send("%PDF-1.4"u8.ToArray(), "quote.exe")).StatusCode);
        Assert.Equal(("quote.pdf", "application/pdf"), portal.Document);
    }

    [Fact]
    public async Task The_phone_app_may_call_from_its_own_origin_and_other_sites_may_not()
    {
        using var factory = Factory();
        async Task<bool> Allowed(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/me");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "GET");
            request.Headers.Add("Access-Control-Request-Headers", "authorization,x-client");
            var answer = await factory.Client(kind: null).SendAsync(request);
            Assert.False(answer.Headers.Contains("Access-Control-Allow-Credentials"));
            return answer.Headers.Contains("Access-Control-Allow-Origin");
        }

        Assert.True(await Allowed("capacitor://localhost"));
        Assert.True(await Allowed("https://localhost"));
        Assert.False(await Allowed("https://evil.example"));
    }
}
