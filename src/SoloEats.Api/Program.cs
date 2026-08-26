using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SoloEats.Api;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer;
using SoloEats.Importer.Discovery;
using SoloEats.Notifications;
using SoloEats.Planner;
using SoloEats.Importer.Scaling;
using SoloEats.Infrastructure;
using SoloEats.Api.Localization;
using SoloEats.Infrastructure.Seeding;

public partial class Program
{
    public static async Task Main(string[] args)
    {
        var app = await BuildAsync(args);
        app.Run();
    }

    internal static async Task<WebApplication> BuildAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Diet engine first; AddSoloEatsData overrides its empty alias index with the EF-backed one.
        builder.Services.AddDietEngine();
        builder.Services.AddSoloEatsData(
            builder.Configuration.GetConnectionString("Default")
            ?? "Host=localhost;Database=soloates;Username=postgres;Password=postgres");

        builder.Services.AddIdentityCore<IdentityUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<SoloEatsDbContext>()
            .AddSignInManager();

        var jwtKey = builder.Configuration["Jwt:Key"] ?? "dev-only-signing-key-change-me-in-production-0123456789";
        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            });
        builder.Services.AddAuthorization();
        builder.Services.AddRazorPages();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IUserContext, HttpUserContext>();

        builder.Services.AddScoped<DietSeeder>();
        builder.Services.AddSingleton(sp => sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BillingOptions>>().Value);
        builder.Services.AddSingleton<IStripeGateway, StripeGateway>();
        builder.Services.AddScoped<BillingService>();
        builder.Services.AddSoloEatsNotifications(o =>
        {
            o.Host = builder.Configuration["Email:Host"];
            o.Port = builder.Configuration.GetValue<int?>("Email:Port") ?? 587;
            o.UserName = builder.Configuration["Email:UserName"];
            o.Password = builder.Configuration["Email:Password"];
            o.FromAddress = builder.Configuration["Email:From"] ?? o.FromAddress;
            o.PublicBaseUrl = builder.Configuration["App:PublicBaseUrl"] ?? o.PublicBaseUrl;
        });
        builder.Services.AddSoloEatsDiscovery(
            o => o.DailyBudget = builder.Configuration.GetValue<int?>("Seo:DailyBudget") ?? 200,
            s =>
            {
                s.GoogleApiKey = builder.Configuration["Seo:GoogleApiKey"];
                s.GoogleCx = builder.Configuration["Seo:GoogleCx"];
            });
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

        builder.Services.AddSoloEatsPlanner();
        builder.Services.AddOutputCache();
        builder.Services.Configure<BillingOptions>(o =>
        {
            o.SecretKey = builder.Configuration["Billing:SecretKey"];
            o.WebhookSecret = builder.Configuration["Billing:WebhookSecret"];
            o.PriceMonthly = builder.Configuration["Billing:PriceMonthly"];
            o.PriceYearly = builder.Configuration["Billing:PriceYearly"];
        });
        builder.Services.AddSoloEatsImporter(o =>
        {
            o.ApiKey = builder.Configuration["Llm:ApiKey"];
            o.BaseUrl = builder.Configuration["Llm:BaseUrl"] ?? o.BaseUrl;
            o.Model = builder.Configuration["Llm:Model"] ?? o.Model;
        });

        // Hangfire-backed queue when configured; otherwise the inline default keeps imports synchronous.
        var hangfireConnection = builder.Configuration.GetConnectionString("Hangfire");
        if (!string.IsNullOrEmpty(hangfireConnection))
        {
            builder.Services.AddHangfire(h => h
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(c => c.UseNpgsqlConnection(hangfireConnection)));
            builder.Services.AddHangfireServer();
            // Swap the inline default for background processing.
            builder.Services.RemoveAll<IImportJobQueue>();
            builder.Services.AddScoped<IImportJobQueue, HangfireImportJobQueue>();
        }

        // Static price IDs for webhook → plan mapping.
        BillingConfig.PriceMonthly = builder.Configuration["Billing:PriceMonthly"];
        BillingConfig.PriceYearly = builder.Configuration["Billing:PriceYearly"];

        var app = builder.Build();

        app.UseStaticFiles();
        app.UseLocale();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseOutputCache();

        MapAuthEndpoints(app);
        MapProfileEndpoints(app);
        app.MapRecipeEndpoints();
        app.MapFridgeEndpoints();
        app.MapPlanEndpoints();
        app.MapSeoEndpoints();
        app.MapBillingEndpoints();
        app.MapSummaryEndpoints();
        app.MapNotificationEndpoints();
        app.MapAdminEndpoints();
        app.MapCustomDietEndpoints();
        app.MapI18nEndpoints();
        app.MapRazorPages();

        // Nightly candidate-pool warm-up when a Hangfire server is configured (task 1.4).
        if (!string.IsNullOrEmpty(hangfireConnection))
        {
            RecurringJob.AddOrUpdate<CandidatePoolWarmupJob>("candidate-pool-warmup",
                job => job.RunAsync(null), Cron.Daily);
            // Nightly SEO discovery batch within the daily budget.
            RecurringJob.AddOrUpdate<RecipeDiscoveryService>("seo-discovery",
                job => job.RunDailyBatchAsync(CancellationToken.None), Cron.Daily);
            // Retention emails.
            RecurringJob.AddOrUpdate<ExpiryDigestJob>("expiry-digest",
                job => job.RunAsync(CancellationToken.None), Cron.Daily(8));
            RecurringJob.AddOrUpdate<PlanReminderJob>("plan-reminders",
                job => job.RunAsync(CancellationToken.None), Cron.Daily(15));
        }

        if (!string.IsNullOrEmpty(hangfireConnection))
            app.UseHangfireDashboard("/hangfire");

        await ApplyMigrationsAndSeedAsync(app);
        return app;
    }

    private static async Task ApplyMigrationsAndSeedAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SoloEatsDbContext>();
        if (db.Database.IsNpgsql())
            await db.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<DietSeeder>().ApplyAsync();

        // Idempotent backfill: recipes imported before the scaling feature get their 1-serving snapshot.
        await scope.ServiceProvider.GetRequiredService<ServingSnapshotService>().BackfillAllAsync();
    }

    private static void MapAuthEndpoints(WebApplication app)
    {
        app.MapPost("/api/auth/register", async Task<IResult> (
            RegisterRequest request,
            UserManager<IdentityUser> users) =>
        {
            var user = new IdentityUser { UserName = request.Email, Email = request.Email };
            var result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded)
                return Results.ValidationProblem(result.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));

            return Results.Ok(new AuthResponse(CreateToken(user)));
        });

        app.MapPost("/api/auth/login", async Task<IResult> (
            LoginRequest request,
            SignInManager<IdentityUser> signIn,
            UserManager<IdentityUser> users) =>
        {
            var user = await users.FindByEmailAsync(request.Email);
            if (user is null)
                return Results.Unauthorized();

            var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: false);
            if (!result.Succeeded)
                return Results.Unauthorized();

            return Results.Ok(new AuthResponse(CreateToken(user)));
        });
    }

    private static string CreateToken(IdentityUser user)
    {
        var jwtKey = "dev-only-signing-key-change-me-in-production-0123456789";
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.Name, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTimeOffset.UtcNow.AddDays(30).UtcDateTime,
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static void MapProfileEndpoints(WebApplication app)
    {
        var me = app.MapGroup("/api/me").RequireAuthorization();

        me.MapGet("/profile", async (IUserContext userContext) =>
        {
            var profile = await userContext.GetProfileAsync();
            return profile is null
                ? Results.NotFound(new SetupRequiredResponse("setup_required", "No diet profile yet."))
                : Results.Ok(ProfileResponse.From(profile));
        });

        me.MapPut("/profile", async Task<IResult> (
            UpdateProfileRequest request,
            IUserContext userContext,
            SoloEats.Infrastructure.SoloEatsDbContext db,
            ISubscriptionLimits limits) =>
        {
            var userId = userContext.UserId!;
            var validation = request.Validate();
            if (validation is not null)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["request"] = [validation] });

            var profile = await db.DietProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            var isModeChange = profile is not null && profile.Mode != request.Mode;

            if (isModeChange)
            {
                var decision = await limits.CheckPatternSwitchAsync(userId);
                if (!decision.Allowed)
                    return Results.Json(new UpgradeRequiredResponse("upgrade_required", "upgrade_required", decision.Reason), statusCode: 402);
            }

            if (profile is null)
            {
                profile = new DietProfile { UserId = userId };
                db.DietProfiles.Add(profile);
            }
            else if (isModeChange)
            {
                await limits.RecordPatternSwitchAsync(userId);
            }

            profile.Mode = request.Mode;
            profile.Preference = request.Preference;
            profile.DailyCalorieTarget = request.DailyCalorieTarget;

            await db.SaveChangesAsync();
            return Results.Ok(ProfileResponse.From(profile));
        });

        me.MapGet("/blacklist", async Task<IResult> (
            IUserContext userContext,
            SoloEats.Infrastructure.SoloEatsDbContext db) =>
        {
            var items = await db.ProfileBlacklistItems
                .Where(i => i.UserId == userContext.UserId)
                .Include(i => i.Ingredient)
                .OrderBy(i => i.Ingredient.CanonicalName)
                .Select(i => new BlacklistItemResponse(i.Id, i.Ingredient.CanonicalName))
                .ToListAsync();
            return Results.Ok(items);
        }).RequireDietProfile();

        me.MapPost("/blacklist", async Task<IResult> (
            AddBlacklistItemRequest request,
            IUserContext userContext,
            SoloEats.Infrastructure.SoloEatsDbContext db,
            IIngredientResolver resolver) =>
        {
            var resolution = resolver.Resolve(request.IngredientName);
            if (resolution.Unresolved)
            {
                var suggestions = await SuggestIngredients(db, request.IngredientName);
                return Results.Json(new
                {
                    error = "unknown_ingredient",
                    messageKey = "error.unknown_ingredient",
                    message = $"Could not resolve '{request.IngredientName}'.",
                    suggestions,
                }, statusCode: 422);
            }

            var userId = userContext.UserId!;
            var ingredientId = resolution.IngredientId!.Value;
            var exists = await db.ProfileBlacklistItems.AnyAsync(i => i.UserId == userId && i.IngredientId == ingredientId);
            if (exists)
                return Results.Json(new { error = "duplicate", messageKey = "error.duplicate", message = "Ingredient is already on your blacklist." }, statusCode: 409);

            var item = new ProfileBlacklistItem
            {
                UserId = userId,
                IngredientId = ingredientId,
                CreatedAtUtc = DateTimeOffset.UtcNow,
            };
            db.ProfileBlacklistItems.Add(item);
            await db.SaveChangesAsync();
            return Results.Created($"/api/me/blacklist/{item.Id}", new BlacklistItemResponse(item.Id, resolution.CanonicalName!));
        }).RequireDietProfile();

        me.MapDelete("/blacklist/{id:int}", async Task<IResult> (
            int id,
            IUserContext userContext,
            SoloEats.Infrastructure.SoloEatsDbContext db) =>
        {
            var item = await db.ProfileBlacklistItems
                .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userContext.UserId);
            if (item is null) return Results.NotFound();
            db.ProfileBlacklistItems.Remove(item);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireDietProfile();

        app.MapGet("/api/ingredients/search", async Task<IResult> (
            string q,
            SoloEats.Infrastructure.SoloEatsDbContext db) =>
        {
            var results = await SuggestIngredients(db, q, take: 10);
            return Results.Ok(results);
        }).RequireAuthorization();
    }

    private static async Task<string[]> SuggestIngredients(SoloEats.Infrastructure.SoloEatsDbContext db, string query, int take = 5)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        var normalized = AliasResolver.Normalize(query);
        return await db.Ingredients
            .Where(i => i.CanonicalName.ToLower().Contains(normalized))
            .OrderBy(i => i.CanonicalName)
            .Take(take)
            .Select(i => i.CanonicalName)
            .ToArrayAsync();
    }
}

public sealed record RegisterRequest(string Email, string Password);
public sealed record LoginRequest(string Email, string Password);
public sealed record AuthResponse(string Token);

public sealed record UpdateProfileRequest(DietMode Mode, DietPreference Preference, int? DailyCalorieTarget)
{
    public string? Validate()
    {
        if (!Enum.IsDefined(Mode)) return "Unknown dietary mode.";
        if (!Enum.IsDefined(Preference)) return "Unknown preference.";
        if (DailyCalorieTarget is { } kcal && kcal is < 800 or > 6000)
            return "Daily calorie target must be between 800 and 6000 kcal.";
        return null;
    }
}

public sealed record ProfileResponse(DietMode Mode, DietPreference Preference, int? DailyCalorieTarget)
{
    public static ProfileResponse From(DietProfile profile) =>
        new(profile.Mode, profile.Preference, profile.DailyCalorieTarget);
}

public sealed record BlacklistItemResponse(int Id, string CanonicalName);
public sealed record AddBlacklistItemRequest(string IngredientName);
public sealed record UpgradeRequiredResponse(string Error, string MessageKey, string Message);
