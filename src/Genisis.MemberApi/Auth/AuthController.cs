using System.Text.RegularExpressions;
using Genisis.MemberApi.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Genisis.MemberApi.Auth;

/// <summary>Step 1 of signing in.</summary>
/// <param name="MemberNo">Member ID on the card.</param>
/// <param name="DateOfBirth">The principal's date of birth.</param>
public sealed record StartRequest(string? MemberNo, DateOnly? DateOfBirth);

/// <summary>The answer to step 1, the same whether or not the details were right.</summary>
/// <param name="ChallengeId">To send back with the code.</param>
/// <param name="ExpiresInMinutes">Life of the code.</param>
public sealed record StartResult(Guid ChallengeId, int ExpiresInMinutes);

/// <summary>Step 2 of signing in.</summary>
/// <param name="ChallengeId">From step 1.</param>
/// <param name="Code">The six digits.</param>
public sealed record VerifyRequest(Guid? ChallengeId, string? Code);

/// <summary>The app's refresh token. A browser sends its cookie instead.</summary>
/// <param name="RefreshToken">The token.</param>
public sealed record RefreshRequest(string? RefreshToken);

/// <summary>A signed-in session.</summary>
/// <param name="AccessToken">Goes in the Authorization header.</param>
/// <param name="ExpiresInSeconds">Life of the access token.</param>
/// <param name="RefreshToken">For the phone app only; a browser gets it as an HttpOnly cookie that scripts cannot read.</param>
public sealed record SessionResult(string AccessToken, int ExpiresInSeconds, string? RefreshToken);

/// <summary>
/// Signing in: member ID and date of birth, then a one-time code. The <c>X-Client</c> header says who is calling: <c>web</c> gets the refresh token as a
/// cookie, <c>app</c> in the answer. Requiring that header also stops other sites from using the cookie: a page elsewhere cannot add it.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/auth")]
[EnableRateLimiting(RateLimits.SignIn)]
public sealed partial class AuthController(IAuthStore store, TokenService tokens, CodeQueue queue, IOptions<AuthOptions> options, TimeProvider time, IHostEnvironment environment,
    ILogger<AuthController> log) : ControllerBase
{
    internal const string CookieName = "mp_refresh";
    internal const string ClientHeader = "X-Client";
    private const string SignInAgain = "Please sign in again.";

    [GeneratedRegex("^[0-9]{6}$")]
    private static partial Regex SixDigits();

    /// <summary>Sends a code when the details match. The answer is the same when they do not.</summary>
    [HttpPost("start")]
    public async Task<ActionResult<StartResult>> Start(StartRequest request)
    {
        var memberNo = request.MemberNo?.Replace(" ", "").Trim().ToUpperInvariant() ?? "";
        if (memberNo.Length == 0) ModelState.AddModelError("memberNo", "Enter your member ID.");
        if (request.DateOfBirth is null) ModelState.AddModelError("dateOfBirth", "Enter your date of birth.");
        if (!ModelState.IsValid) return ValidationProblem();

        var challengeId = Guid.NewGuid();
        if (memberNo.Length <= 15 && request.DateOfBirth!.Value.Year >= 1880)
        {
            var code = TokenService.NewCode();
            var contact = await store.StartAsync(challengeId, memberNo, request.DateOfBirth.Value, tokens.HashCode(challengeId, code), options.Value.CodeMinutes,
                HttpContext.Connection.RemoteIpAddress?.ToString());
            if (contact is not null && !queue.TryAdd(new CodeMessage(contact, code))) log.LogError("The sign-in code queue is full; a code was dropped");
        }

        return new StartResult(challengeId, options.Value.CodeMinutes);
    }

    /// <summary>Checks the code and signs in.</summary>
    [HttpPost("verify")]
    public async Task<ActionResult<SessionResult>> Verify(VerifyRequest request)
    {
        if (Client() is not { } client) return MissingClient();
        var code = request.Code?.Replace(" ", "") ?? "";
        var memberNo = request.ChallengeId is { } id && SixDigits().IsMatch(code) ? await store.VerifyAsync(id, tokens.HashCode(id, code)) : null;
        if (memberNo is null) return Problem("That code isn’t right, or it has expired. Check it, or ask for a new one.", statusCode: StatusCodes.Status401Unauthorized);

        var now = time.GetUtcNow().UtcDateTime;
        var expires = client == "app" ? now.AddDays(options.Value.DeviceSessionDays) : now.AddHours(options.Value.WebSessionHours);
        var refresh = TokenService.NewRefreshToken();
        await store.OpenSessionAsync(memberNo, TokenService.HashRefreshToken(refresh), client, expires);
        return Session(memberNo, refresh, client, expires);
    }

    /// <summary>A new access token for a session that is still open.</summary>
    [HttpPost("refresh")]
    [EnableRateLimiting(RateLimits.Refresh)]
    public async Task<ActionResult<SessionResult>> Refresh(RefreshRequest? request)
    {
        if (Client() is not { } client) return MissingClient();
        var token = client == "app" ? request?.RefreshToken : Request.Cookies[CookieName];
        if (string.IsNullOrEmpty(token) || token.Length > 100) return Problem(SignInAgain, statusCode: StatusCodes.Status401Unauthorized);

        var next = TokenService.NewRefreshToken();
        var session = await store.RefreshAsync(TokenService.HashRefreshToken(token), TokenService.HashRefreshToken(next));
        if (session is not null && session.Client == client) return Session(session.MemberNo, next, client, session.ExpiresUtc);
        if (client == "web") Response.Cookies.Delete(CookieName, Cookie(null));
        return Problem(SignInAgain, statusCode: StatusCodes.Status401Unauthorized);
    }

    /// <summary>Ends the session.</summary>
    [HttpPost("sign-out")]
    [EnableRateLimiting(RateLimits.Refresh)]
    public async Task<IActionResult> EndSession(RefreshRequest? request)
    {
        if (Client() is not { } client) return MissingClient();
        var token = client == "app" ? request?.RefreshToken : Request.Cookies[CookieName];
        if (!string.IsNullOrEmpty(token) && token.Length <= 100) await store.SignOutAsync(TokenService.HashRefreshToken(token));
        if (client == "web") Response.Cookies.Delete(CookieName, Cookie(null));
        return NoContent();
    }

    private SessionResult Session(string memberNo, string refresh, string client, DateTime expiresUtc)
    {
        if (client == "web") Response.Cookies.Append(CookieName, refresh, Cookie(expiresUtc));
        return new SessionResult(tokens.AccessToken(memberNo), options.Value.AccessTokenMinutes * 60, client == "app" ? refresh : null);
    }

    private CookieOptions Cookie(DateTime? expiresUtc) => new()
    {
        HttpOnly = true,
        Secure = !environment.IsDevelopment() || Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expiresUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(expiresUtc.Value, DateTimeKind.Utc)),
    };

    private string? Client() => Request.Headers[ClientHeader].ToString() switch { "web" => "web", "app" => "app", _ => null };

    private ObjectResult MissingClient() => Problem($"The {ClientHeader} header must be web or app.", statusCode: StatusCodes.Status400BadRequest);
}
