using Microsoft.Extensions.Logging;
namespace SoloEats.Notifications;

public sealed class EmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "no-reply@soloates.example";
    public string FromName { get; set; } = "SoloEats";

    /// <summary>Base URL used for unsubscribe links inside emails.</summary>
    public string PublicBaseUrl { get; set; } = "https://soloates.example";
}

/// <summary>Low-level sending abstraction (no preference/log logic).</summary>
public interface IEmailSender
{
    bool IsConfigured { get; }

    /// <summary>Sends an HTML email. Extra headers carry List-Unsubscribe etc.</summary>
    Task SendAsync(string to, string subject, string htmlBody, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default);
}

/// <summary>SMTP implementation over System.Net.Mail.</summary>
public sealed class SmtpEmailSender(EmailOptions options, ILogger<SmtpEmailSender>? logger = null) : IEmailSender
{
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.Host);

    public Task SendAsync(string to, string subject, string htmlBody, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default)
    {
        var message = new System.Net.Mail.MailMessage
        {
            From = new System.Net.Mail.MailAddress(options.FromAddress, options.FromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true,
        };
        message.To.Add(to);
        if (headers is not null)
            foreach (var (key, value) in headers)
                message.Headers[key] = value;

        using var client = new System.Net.Mail.SmtpClient(options.Host, options.Port)
        {
            EnableSsl = true,
            Credentials = options.UserName is null
                ? null
                : new System.Net.NetworkCredential(options.UserName, options.Password),
        };
        return client.SendMailAsync(message, ct);
    }
}

/// <summary>Logs and discards — used when no SMTP provider is configured.</summary>
public sealed class NullEmailSender(ILogger<NullEmailSender>? logger = null) : IEmailSender
{
    public bool IsConfigured => false;

    public Task SendAsync(string to, string subject, string htmlBody, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default)
    {
        logger?.LogDebug("Email skipped (no provider configured): to={To} subject={Subject}", to, subject);
        return Task.CompletedTask;
    }
}
