using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;

namespace SoloEats.Infrastructure;

public class SoloEatsDbContext(DbContextOptions<SoloEatsDbContext> options)
    : IdentityDbContext<Microsoft.AspNetCore.Identity.IdentityUser>(options)
{
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<IngredientAlias> IngredientAliases => Set<IngredientAlias>();
    public DbSet<DietRuleSet> DietRuleSets => Set<DietRuleSet>();
    public DbSet<DietRule> DietRules => Set<DietRule>();
    public DbSet<MacroPreference> MacroPreferences => Set<MacroPreference>();
    public DbSet<DietProfile> DietProfiles => Set<DietProfile>();
    public DbSet<ProfileBlacklistItem> ProfileBlacklistItems => Set<ProfileBlacklistItem>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();
    public DbSet<ImportRejection> ImportRejections => Set<ImportRejection>();
    public DbSet<RecipeServingSnapshot> RecipeServingSnapshots => Set<RecipeServingSnapshot>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<PublicRecipeIndex> PublicRecipeIndex => Set<PublicRecipeIndex>();
    public DbSet<DiscoveryRejection> DiscoveryRejections => Set<DiscoveryRejection>();
    public DbSet<DiscoveryRunLog> DiscoveryRunLogs => Set<DiscoveryRunLog>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<ProcessedWebhookEvent> ProcessedWebhookEvents => Set<ProcessedWebhookEvent>();
    public DbSet<UsageEvent> UsageEvents => Set<UsageEvent>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();
    public DbSet<ProductLookupCache> ProductLookupCaches => Set<ProductLookupCache>();
    public DbSet<UnresolvedIngredientName> UnresolvedIngredientNames => Set<UnresolvedIngredientName>();
    public DbSet<CustomDietMode> CustomDietModes => Set<CustomDietMode>();
    public DbSet<CustomDietRule> CustomDietRules => Set<CustomDietRule>();
    public DbSet<CustomDietModeVersion> CustomDietModeVersions => Set<CustomDietModeVersion>();
    public DbSet<MealPlan> MealPlans => Set<MealPlan>();
    public DbSet<PlannedMeal> PlannedMeals => Set<PlannedMeal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SoloEatsDbContext).Assembly);
    }
}
