using SoloEats.Api.Localization;

namespace SoloEats.Api;

public static class I18nEndpoints
{
    public static void MapI18nEndpoints(this WebApplication app)
    {
        app.MapGet("/api/i18n/{locale}", (string locale) =>
        {
            var strings = AppStrings.Create(locale);
            return Results.Ok(new
            {
                locale = strings.Locale,
                strings = strings.GetAll(),
            });
        });
    }
}
