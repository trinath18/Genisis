using Genisis.MemberApi.Auth;
using Genisis.MemberApi.Common;
using Genisis.MemberApi.Letters;
using Genisis.MemberApi.Portal;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

// The member portal's own host: it faces the internet, so it holds nothing of the staff API (docs/member-portal.md).
var builder = WebApplication.CreateBuilder(args);
StartupChecks.Validate(builder.Configuration, builder.Environment);

builder.Services.Configure<PortalOptions>(builder.Configuration.GetSection("Portal"));
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"));
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BusinessClock>();
builder.Services.AddSingleton<MemberDb>();
builder.Services.AddSingleton<IAuthStore, AuthStore>();
builder.Services.AddSingleton<IPortalStore, PortalStore>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<LetterPdf>();
builder.Services.AddSingleton<CodeQueue>();
builder.Services.AddHostedService<CodeDispatcher>();
if (builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration["Email:Host"])) builder.Services.AddSingleton<ICodeSender, ConsoleCodeSender>();
else builder.Services.AddSingleton<ICodeSender, EmailCodeSender>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<TokenService>((options, tokens) =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = TokenService.Issuer,
        ValidAudience = TokenService.Issuer,
        IssuerSigningKey = tokens.SigningKey,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = JwtRegisteredClaimNames.Sub,
        ClockSkew = TimeSpan.FromSeconds(30),
    };
});
builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// The phone app's pages come from capacitor://localhost (iOS) and https://localhost (Android). Cookies are not allowed across origins: the app does not use them.
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy => policy.WithOrigins(origins).WithMethods("GET", "POST").WithHeaders("Authorization", "Content-Type", AuthController.ClientHeader)
    .WithExposedHeaders("Content-Disposition").SetPreflightMaxAge(TimeSpan.FromHours(1))));

builder.Services.AddPortalRateLimits();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    if (context.ProblemDetails.Status == StatusCodes.Status500InternalServerError) context.ProblemDetails.Detail = "Something went wrong on our side. Please try again in a moment.";
});
builder.Services.AddControllers();
if (builder.Configuration.GetValue<bool>("Proxy:TrustForwardedHeaders"))
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        // Only for a host behind exactly one proxy that sets these headers itself (Railway, IIS, nginx): the last address in the list is the one it saw.
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.Use(async (http, next) =>
{
    var headers = http.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=(), payment=()";
    headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
    if (http.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    // Vite puts a hash in the names under /assets, so they can be kept; the pages that name them cannot.
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = context.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
});
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Map("/api/{**rest}", () => Results.Problem("There is nothing at this address.", statusCode: StatusCodes.Status404NotFound)).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();

/// <summary>The entry point, visible to the tests.</summary>
public partial class Program;
