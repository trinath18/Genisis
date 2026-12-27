using System.Collections.Concurrent;
using Genisis.MemberApi.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Genisis.MemberApi.Tests;

/// <summary>Keeps the codes instead of sending them.</summary>
public sealed class Outbox : ICodeSender
{
    private readonly ConcurrentQueue<CodeMessage> _sent = new();

    public Task SendAsync(CodeMessage message, CancellationToken cancellation)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    /// <summary>The next code sent, or null when none comes.</summary>
    public async Task<CodeMessage?> NextAsync(int milliseconds = 3000)
    {
        for (var waited = 0; waited < milliseconds; waited += 20)
        {
            if (_sent.TryDequeue(out var message)) return message;
            await Task.Delay(20);
        }

        return null;
    }
}

/// <summary>The member API in memory, set up as in production, with the stores a test gives it.</summary>
public sealed class PortalFactory(Action<IServiceCollection>? services = null, string? database = null, int signInsPerMinute = 1000) : WebApplicationFactory<Program>
{
    public Outbox Outbox { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Auth:JwtKey", "test-signing-key-0123456789-abcdefghijklmnop");
        builder.UseSetting("Auth:RequestsPerMinute", signInsPerMinute.ToString());
        builder.UseSetting("ConnectionStrings:MainDb", database ?? "Server=nowhere.invalid;Connect Timeout=1");
        builder.UseSetting("Email:Host", "mail.example.com");
        builder.UseSetting("Email:From", "portal@example.com");
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<ICodeSender>(Outbox);
            services?.Invoke(s);
        });
    }

    /// <summary>A client on https, as the cookie is Secure.</summary>
    public HttpClient Client(string? member = null, string? kind = "web")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        if (kind is not null) client.DefaultRequestHeaders.Add("X-Client", kind);
        if (member is not null) client.DefaultRequestHeaders.Authorization = new("Bearer", Services.GetRequiredService<TokenService>().AccessToken(member));
        return client;
    }
}
