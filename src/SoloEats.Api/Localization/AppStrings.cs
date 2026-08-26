using System.Collections.Concurrent;
using System.Text.Json;

namespace SoloEats.Api.Localization;

/// <summary>
/// Localized string lookup with locale fallback chain (de-DE → en-US).
/// Keys are loaded from embedded JSON dictionaries in Localization/.
/// </summary>
public interface IAppStrings
{
    string this[string key] { get; }
    IReadOnlyDictionary<string, string> GetAll();
    string Locale { get; }
}

public sealed class AppStrings : IAppStrings
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Cache = new();
    private static readonly string[] SupportedLocales = ["en-US", "de-DE"];

    private readonly IReadOnlyDictionary<string, string> _strings;

    public string Locale { get; }

    private AppStrings(string locale, IReadOnlyDictionary<string, string> strings)
    {
        Locale = locale;
        _strings = strings;
    }

    public string this[string key] =>
        _strings.TryGetValue(key, out var value) ? value
        : Fallback().TryGetValue(key, out var fb) ? fb
        : key; // missing key returns the key itself (debug-visible)

    public IReadOnlyDictionary<string, string> GetAll() => _strings;

    public static AppStrings Create(string? locale = null)
    {
        locale = NormalizeLocale(locale);
        var strings = LoadWithFallback(locale);
        return new AppStrings(locale, strings);
    }

    private static IReadOnlyDictionary<string, string> Fallback() =>
        LoadWithFallback("en-US");

    private static string NormalizeLocale(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale)) return "en-US";
        // Accept "de", "de-DE", "de_DE" → normalize to "de-DE"
        var normalized = locale.Replace('_', '-');
        if (normalized.Length == 2)
            normalized = normalized.ToLowerInvariant() switch
            {
                "de" => "de-DE",
                "en" => "en-US",
                _ => "en-US"
            };
        return SupportedLocales.Contains(normalized) ? normalized : "en-US";
    }

    private static IReadOnlyDictionary<string, string> LoadWithFallback(string locale)
    {
        return Cache.GetOrAdd(locale, loc =>
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Load en-US first (base), then overlay target locale.
            foreach (var l in new[] { "en-US", loc }.Distinct())
            {
                foreach (var kv in LoadLocale(l))
                    result[kv.Key] = kv.Value;
            }
            return result;
        });
    }

    private static IReadOnlyDictionary<string, string> LoadLocale(string locale)
    {
        var assembly = typeof(AppStrings).Assembly;
        var resourceName = $"SoloEats.Api.Localization.{locale}.json";
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        using var doc = JsonDocument.Parse(stream);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in doc.RootElement.EnumerateObject())
            result[prop.Name] = prop.Value.GetString() ?? prop.Name;
        return result;
    }
}
