using System.Threading.Channels;
using Genisis.MemberApi.Common;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Genisis.MemberApi.Auth;

/// <summary>A one-time code on its way to a member.</summary>
/// <param name="Contact">Where it goes.</param>
/// <param name="Code">The six digits.</param>
public sealed record CodeMessage(CodeContact Contact, string Code);

/// <summary>The contact details the membership has.</summary>
public sealed record CodeContact
{
    /// <summary>Membership number.</summary>
    public required string MemberNo { get; init; }

    /// <summary>The principal's name.</summary>
    public string? Name { get; init; }

    /// <summary>Registered e-mail.</summary>
    public string? Email { get; init; }

    /// <summary>Registered mobile number.</summary>
    public string? Mobile { get; init; }
}

/// <summary>
/// Sends a code. This is the place to add SMS: implement it for the provider, use <see cref="CodeContact.Mobile"/>, and register it in Program.cs.
/// </summary>
public interface ICodeSender
{
    /// <summary>Sends the code, or throws.</summary>
    Task SendAsync(CodeMessage message, CancellationToken cancellation);
}

/// <summary>Sends the code by e-mail.</summary>
public sealed class EmailCodeSender(IOptions<EmailOptions> email, IOptions<PortalOptions> portal, IOptions<AuthOptions> auth, ILogger<EmailCodeSender> log) : ICodeSender
{
    /// <inheritdoc />
    public async Task SendAsync(CodeMessage message, CancellationToken cancellation)
    {
        if (string.IsNullOrWhiteSpace(message.Contact.Email) || !MailboxAddress.TryParse(message.Contact.Email, out var to))
        {
            log.LogWarning("A sign-in code could not be sent: the membership has no usable e-mail address.");
            return;
        }

        var options = email.Value;
        var brand = portal.Value.BrandName;
        var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(brand, options.From));
        mail.To.Add(to);
        mail.Subject = $"Your {brand} sign-in code";
        mail.Body = new TextPart("plain")
        {
            Text = $"Your sign-in code is {message.Code}\n\nIt works once, for {auth.Value.CodeMinutes} minutes. We never ask for it by phone or message.\n"
                + "If you didn't try to sign in, you can ignore this e-mail.\n\n" + brand,
        };

        using var client = new SmtpClient { Timeout = 20_000 };
        var security = Enum.TryParse<SecureSocketOptions>(options.Security, true, out var parsed) ? parsed : SecureSocketOptions.StartTls;
        await client.ConnectAsync(options.Host, options.Port, security, cancellation);
        if (!string.IsNullOrEmpty(options.User)) await client.AuthenticateAsync(options.User, options.Password ?? "", cancellation);
        await client.SendAsync(mail, cancellation);
        await client.DisconnectAsync(true, cancellation);
    }
}

/// <summary>Development only: writes the code to the console, so the portal runs without a mail server.</summary>
public sealed class ConsoleCodeSender(ILogger<ConsoleCodeSender> log) : ICodeSender
{
    /// <inheritdoc />
    public Task SendAsync(CodeMessage message, CancellationToken cancellation)
    {
        log.LogInformation("DEVELOPMENT sign-in code for {Member}: {Code}", message.Contact.MemberNo, message.Code);
        return Task.CompletedTask;
    }
}

/// <summary>Codes waiting to be sent. Sending happens after the answer, so its time does not tell whether the member exists.</summary>
public sealed class CodeQueue
{
    private readonly Channel<CodeMessage> _channel = Channel.CreateBounded<CodeMessage>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>Adds a code; false when the queue is full.</summary>
    public bool TryAdd(CodeMessage message) => _channel.Writer.TryWrite(message);

    /// <summary>The codes to send, as they come.</summary>
    public IAsyncEnumerable<CodeMessage> ReadAllAsync(CancellationToken cancellation) => _channel.Reader.ReadAllAsync(cancellation);
}

/// <summary>Sends the queued codes, trying each twice.</summary>
public sealed class CodeDispatcher(CodeQueue queue, ICodeSender sender, ILogger<CodeDispatcher> log) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) =>
        await Parallel.ForEachAsync(queue.ReadAllAsync(stoppingToken), new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = stoppingToken }, async (message, cancellation) =>
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    await sender.SendAsync(message, cancellation);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellation.IsCancellationRequested)
                {
                    log.LogError(ex, "Sending a sign-in code failed (attempt {Attempt} of 2)", attempt);
                    if (attempt == 1) await Task.Delay(TimeSpan.FromSeconds(2), cancellation);
                }
            }
        });
}
