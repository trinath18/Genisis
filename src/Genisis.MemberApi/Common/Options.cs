using System.Text;

namespace Genisis.MemberApi.Common;

/// <summary>What the member sees that differs between installations (section <c>Portal</c>).</summary>
public sealed class PortalOptions
{
    /// <summary>The name shown in the app, on the card and in e-mails.</summary>
    public string BrandName { get; set; } = "Member Portal";

    /// <summary>ISO currency of every amount.</summary>
    public string Currency { get; set; } = "MYR";

    /// <summary>Where members can write for help.</summary>
    public string? SupportEmail { get; set; }

    /// <summary>Where members can call for help.</summary>
    public string? SupportPhone { get; set; }

    /// <summary>The time zone "today" is taken in (admission dates, whether cover has ended).</summary>
    public string TimeZone { get; set; } = "Asia/Kuala_Lumpur";

    /// <summary>
    /// When set, the member's copy of a letter says it is valid for admission until this many days after the admission date. HIS has no such
    /// rule, so nothing is printed until the business gives one.
    /// </summary>
    public int? LetterValidDays { get; set; }

    /// <summary>Largest document a member can attach.</summary>
    public int MaxDocumentMegabytes { get; set; } = 5;
}

/// <summary>Sign-in settings (section <c>Auth</c>).</summary>
public sealed class AuthOptions
{
    /// <summary>Secret of the access tokens and the code hashes: at least 32 bytes, and not the staff API's key.</summary>
    public string JwtKey { get; set; } = "";

    /// <summary>Life of an access token.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Longest a browser stays signed in.</summary>
    public int WebSessionHours { get; set; } = 12;

    /// <summary>Longest the phone app stays signed in.</summary>
    public int DeviceSessionDays { get; set; } = 30;

    /// <summary>Life of a one-time code.</summary>
    public int CodeMinutes { get; set; } = 10;

    /// <summary>Sign-in calls allowed per minute from one address.</summary>
    public int RequestsPerMinute { get; set; } = 10;
}

/// <summary>The mail server the codes are sent through (section <c>Email</c>).</summary>
public sealed class EmailOptions
{
    /// <summary>SMTP server; empty in development, where the code is written to the console instead.</summary>
    public string Host { get; set; } = "";

    /// <summary>SMTP port.</summary>
    public int Port { get; set; } = 587;

    /// <summary>SMTP user, if the server needs one.</summary>
    public string? User { get; set; }

    /// <summary>SMTP password.</summary>
    public string? Password { get; set; }

    /// <summary>Sender address.</summary>
    public string From { get; set; } = "";

    /// <summary><c>StartTls</c>, <c>SslOnConnect</c> or <c>None</c> (a relay on the same network only).</summary>
    public string Security { get; set; } = "StartTls";
}

/// <summary>Stops a badly configured server at start, rather than at a member's first sign-in.</summary>
public static class StartupChecks
{
    /// <summary>Throws with the name of every setting that is missing or unsafe.</summary>
    public static void Validate(IConfiguration configuration, IHostEnvironment environment)
    {
        var problems = new List<string>();
        var auth = configuration.GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions();
        var email = configuration.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions();
        var portal = configuration.GetSection("Portal").Get<PortalOptions>() ?? new PortalOptions();
        if (Encoding.UTF8.GetByteCount(auth.JwtKey) < 32) problems.Add("Auth:JwtKey must be at least 32 bytes.");
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("MainDb"))) problems.Add("ConnectionStrings:MainDb is missing.");
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(portal.TimeZone, out _)) problems.Add($"Portal:TimeZone '{portal.TimeZone}' is not known to this server.");
        if (!environment.IsDevelopment())
        {
            if (auth.JwtKey.StartsWith("development-only", StringComparison.Ordinal)) problems.Add("Auth:JwtKey is the development key.");
            if (string.IsNullOrWhiteSpace(email.Host) || string.IsNullOrWhiteSpace(email.From)) problems.Add("Email:Host and Email:From are needed: members sign in with a code sent by e-mail.");
        }

        if (problems.Count > 0) throw new InvalidOperationException("The member API cannot start. " + string.Join(" ", problems));
    }
}

/// <summary>The date where the members are.</summary>
public sealed class BusinessClock(TimeProvider time, Microsoft.Extensions.Options.IOptions<PortalOptions> options)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    /// <summary>Today, in the portal's time zone.</summary>
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime);
}
