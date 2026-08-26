using Microsoft.Extensions.DependencyInjection;
using SoloEats.Infrastructure;

namespace SoloEats.Notifications;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSoloEatsNotifications(this IServiceCollection services, Action<EmailOptions>? configure = null)
    {
        if (configure is not null) services.Configure(configure);

        services.AddSingleton<EmailOptions>(sp =>
            Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>(sp).Value);
        services.AddSingleton<TemplateRenderer>();
        services.AddSingleton<UnsubscribeTokens>();

        // SMTP when configured; logging no-op otherwise.
        services.AddSingleton<SmtpEmailSender>();
        services.AddSingleton<IEmailSender>(sp =>
            sp.GetRequiredService<SmtpEmailSender>().IsConfigured
                ? sp.GetRequiredService<SmtpEmailSender>()
                : ActivatorUtilities.CreateInstance<NullEmailSender>(sp));

        services.AddScoped<NotificationService>();
        services.AddScoped<ExpiryDigestJob>();
        services.AddScoped<PlanReminderJob>();
        return services;
    }
}
