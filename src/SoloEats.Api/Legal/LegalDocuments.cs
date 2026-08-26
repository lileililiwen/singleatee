using System.Reflection;
using Markdig;

namespace SoloEats.Api.Legal;

public sealed record LegalDocument(string Key, string Title, string Version, string Effective, string Html);

/// <summary>
/// Versioned legal documents compiled into the app as embedded Markdown.
/// Rendering is cached per document; updates are auditable via source control.
/// </summary>
public static class LegalDocuments
{
    private static readonly Dictionary<string, LegalDocument> Documents = new()
    {
        ["privacy"] = new("privacy", "Privacy Policy", "1.0.0", "2026-08-26", Render("privacy")),
        ["terms"] = new("terms", "Terms of Service", "1.0.0", "2026-08-26", Render("terms")),
        ["refund"] = new("refund", "Refund Policy", "1.0.0", "2026-08-26", Render("refund")),
    };

    public static LegalDocument? Get(string key) =>
        Documents.TryGetValue(key, out var doc) ? doc : null;

    public static IEnumerable<LegalDocument> All => Documents.Values;

    private static string Render(string key)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"SoloEats.Api.Legal.{key}.md";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing legal resource '{resourceName}'.");
        using var reader = new StreamReader(stream);
        var markdown = reader.ReadToEnd();

        // Strip front-matter (version metadata shown separately).
        var body = markdown.StartsWith("---")
            ? markdown[(markdown.IndexOf("---", 3, StringComparison.Ordinal) + 3)..].TrimStart()
            : markdown;

        return Markdown.ToHtml(body, new MarkdownPipelineBuilder().UseAdvancedExtensions().Build());
    }
}
