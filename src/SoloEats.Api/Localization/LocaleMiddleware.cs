using SoloEats.Api.Localization;

namespace SoloEats.Api.Localization;

/// <summary>
/// Resolves the request locale: ?lang= query > Accept-Language header > en-US fallback.
/// Stores the resolved IAppStrings in HttpContext.Items["appStrings"].
/// </summary>
public sealed class LocaleMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var locale = ResolveLocale(context);
        context.Items["appStrings"] = AppStrings.Create(locale);
        context.Items["locale"] = locale;
        await next(context);
    }

    private static string ResolveLocale(HttpContext context)
    {
        // 1. ?lang= query parameter (client override via localStorage)
        if (context.Request.Query.TryGetValue("lang", out var lang) && !string.IsNullOrWhiteSpace(lang))
            return AppStrings.Create(lang).Locale;

        // 2. Accept-Language header
        var acceptLang = context.Request.Headers.AcceptLanguage.ToString();
        if (!string.IsNullOrWhiteSpace(acceptLang))
        {
            // Parse highest-quality locale: "de-DE,de;q=0.9,en;q=0.8" → "de-DE"
            var first = acceptLang.Split(',')[0].Trim();
            var localePart = first.Split(';')[0].Trim();
            if (!string.IsNullOrWhiteSpace(localePart))
                return AppStrings.Create(localePart).Locale;
        }

        // 3. Fallback
        return "en-US";
    }
}

public static class LocaleMiddlewareExtensions
{
    public static IApplicationBuilder UseLocale(this IApplicationBuilder app) =>
        app.UseMiddleware<LocaleMiddleware>();
}
