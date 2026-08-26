using System.Reflection;

namespace SoloEats.Notifications;

public static class TemplateKeys
{
    public const string ExpiryDigest = "expiry_digest";
    public const string PlanReminder = "plan_reminder";
    public const string ReEngagement = "re_engagement";
    public const string PaymentFailed = "payment_failed";
    public const string DowngradeNotice = "downgrade_notice";
}

/// <summary>
/// Renders embedded HTML templates with {{token}} substitution.
/// Unknown tokens are left as-is so missing data is visible rather than silently blank.
/// </summary>
public sealed class TemplateRenderer
{
    private readonly Dictionary<string, (string Subject, string Html)> _cache = new();

    public (string Subject, string Html) Render(string templateKey, IReadOnlyDictionary<string, string> tokens)
    {
        if (!_cache.TryGetValue(templateKey, out var template))
        {
            template = Load(templateKey);
            _cache[templateKey] = template;
        }

        var html = template.Html;
        var subject = template.Subject;
        foreach (var (token, value) in tokens)
        {
            html = html.Replace($"{{{{{token}}}}}", value);
            subject = subject.Replace($"{{{{{token}}}}}", value);
        }

        return (subject, html);
    }

    internal static (string Subject, string Html) Load(string templateKey)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"SoloEats.Notifications.Templates.{templateKey}.html";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing email template '{resourceName}'.");

        using var reader = new StreamReader(stream);
        var raw = reader.ReadToEnd();

        // First line: "Subject: ..." — the rest is the body.
        const string subjectPrefix = "Subject:";
        if (!raw.StartsWith(subjectPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Template '{templateKey}' must start with a 'Subject:' line.");

        var lineEnd = raw.IndexOf('\n');
        var subject = raw[subjectPrefix.Length..lineEnd].Trim();
        var body = raw[(lineEnd + 1)..].TrimStart();
        return (subject, body);
    }
}
