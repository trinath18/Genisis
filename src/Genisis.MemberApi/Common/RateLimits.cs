using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace Genisis.MemberApi.Common;

/// <summary>Limits per client address (the per-member limits on codes and guesses are in the database).</summary>
public static class RateLimits
{
    /// <summary>Asking for and entering codes.</summary>
    public const string SignIn = "sign-in";

    /// <summary>Refreshing and ending a session.</summary>
    public const string Refresh = "refresh";

    /// <summary>Sending requests, documents and answers.</summary>
    public const string Write = "write";

    /// <summary>Registers the limits.</summary>
    public static IServiceCollection AddPortalRateLimits(this IServiceCollection services) => services.AddRateLimiter(limiter =>
    {
        limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        limiter.OnRejected = async (context, cancellation) =>
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = context.HttpContext,
                ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Detail = "Too many tries. Wait a minute, then try again." },
            });
        };
        limiter.AddPolicy(SignIn, http => PerMinute(http, SignIn, http.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value.RequestsPerMinute));
        limiter.AddPolicy(Refresh, http => PerMinute(http, Refresh, 60));
        limiter.AddPolicy(Write, http => PerMinute(http, Write, 30));
        limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            http.Request.Path.StartsWithSegments("/api") ? PerMinute(http, "all", 600) : RateLimitPartition.GetNoLimiter("static"));
    });

    private static RateLimitPartition<string> PerMinute(HttpContext http, string policy, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter($"{policy}|{http.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1) });
}
