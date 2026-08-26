using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SoloEats.Domain;

namespace SoloEats.Infrastructure;

public class IngredientConfiguration : IEntityTypeConfiguration<Ingredient>
{
    public void Configure(EntityTypeBuilder<Ingredient> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.CanonicalName).HasMaxLength(128).IsRequired();
        b.HasIndex(x => x.CanonicalName).IsUnique();
        b.Property(x => x.Fodmap).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ScalingClass).HasConversion<string>().HasMaxLength(12);

        b.HasMany(x => x.Aliases)
            .WithOne(a => a.Ingredient)
            .HasForeignKey(a => a.IngredientId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class IngredientAliasConfiguration : IEntityTypeConfiguration<IngredientAlias>
{
    public void Configure(EntityTypeBuilder<IngredientAlias> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Normalized).HasMaxLength(160).IsRequired();
        b.HasIndex(x => x.Normalized).IsUnique();
    }
}

public class DietRuleSetConfiguration : IEntityTypeConfiguration<DietRuleSet>
{
    public void Configure(EntityTypeBuilder<DietRuleSet> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Version).HasMaxLength(32).IsRequired();
        b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.Mode, x.Version }).IsUnique();
        b.HasIndex(x => new { x.Mode, x.IsActive });

        b.HasMany(x => x.Rules)
            .WithOne(r => r.RuleSet)
            .HasForeignKey(r => r.RuleSetId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.Macro)
            .WithOne(m => m.RuleSet)
            .HasForeignKey<MacroPreference>(m => m.RuleSetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class DietRuleConfiguration : IEntityTypeConfiguration<DietRule>
{
    public void Configure(EntityTypeBuilder<DietRule> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Category).HasConversion<string?>(c => c == null ? null : c.ToString(), s => s == null ? null : Enum.Parse<IngredientCategory>(s!)).HasMaxLength(24);
        b.Property(x => x.Reason).HasMaxLength(512).IsRequired();
        b.HasIndex(x => new { x.RuleSetId, x.Kind });
    }
}

public class MacroPreferenceConfiguration : IEntityTypeConfiguration<MacroPreference>
{
    public void Configure(EntityTypeBuilder<MacroPreference> b)
    {
        b.HasKey(x => x.Id);
        // 1:1 with DietRuleSets is enforced by a unique index EF creates on RuleSetId.
    }
}

public class DietProfileConfiguration : IEntityTypeConfiguration<DietProfile>
{
    public void Configure(EntityTypeBuilder<DietProfile> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.UserId).IsUnique();
        b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Preference).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CustomModeId);

        b.HasMany(x => x.BlacklistItems)
            .WithOne()
            .HasForeignKey(i => i.UserId)
            .HasPrincipalKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProfileBlacklistItemConfiguration : IEntityTypeConfiguration<ProfileBlacklistItem>
{
    public void Configure(EntityTypeBuilder<ProfileBlacklistItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.HasIndex(x => new { x.UserId, x.IngredientId }).IsUnique();

        b.HasOne(i => i.Ingredient)
            .WithMany()
            .HasForeignKey(i => i.IngredientId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.SourceUrl).HasMaxLength(1024).IsRequired();
        b.Property(x => x.Title).HasMaxLength(256).IsRequired();
        b.Property(x => x.RuleSetVersion).HasMaxLength(32);
        // Dedupe-on-import: one library entry per user per source URL.
        b.HasIndex(x => new { x.UserId, x.SourceUrl }).IsUnique();
        b.Property(x => x.Verdict).HasConversion<string?>(v => v == null ? null : v.ToString(), s => s == null ? null : Enum.Parse<VerdictType>(s!)).HasMaxLength(20);

        b.HasMany(x => x.Ingredients)
            .WithOne(i => i.Recipe)
            .HasForeignKey(i => i.RecipeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RecipeIngredientConfiguration : IEntityTypeConfiguration<RecipeIngredient>
{
    public void Configure(EntityTypeBuilder<RecipeIngredient> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(256).IsRequired();
        b.Property(x => x.RawQuantity).HasMaxLength(256);
        b.Property(x => x.Category).HasConversion<string?>(c => c == null ? null : c.ToString(), s => s == null ? null : Enum.Parse<IngredientCategory>(s!)).HasMaxLength(24);

        b.HasOne(i => i.Ingredient)
            .WithMany()
            .HasForeignKey(i => i.IngredientId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class RecipeServingSnapshotConfiguration : IEntityTypeConfiguration<RecipeServingSnapshot>
{
    public void Configure(EntityTypeBuilder<RecipeServingSnapshot> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemsJson).HasMaxLength(16_384);
        // One auto snapshot per recipe per serving count.
        b.HasIndex(x => new { x.RecipeId, x.Servings }).IsUnique();

        b.HasOne(x => x.Recipe)
            .WithMany()
            .HasForeignKey(x => x.RecipeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class StockItemConfiguration : IEntityTypeConfiguration<StockItem>
{
    public void Configure(EntityTypeBuilder<StockItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();

        b.HasOne(i => i.Ingredient)
            .WithMany()
            .HasForeignKey(i => i.IngredientId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.UserId, x.IngredientId });
        b.HasIndex(x => new { x.UserId, x.ExpiresOn });
    }
}

public class PublicRecipeIndexConfiguration : IEntityTypeConfiguration<PublicRecipeIndex>
{
    public void Configure(EntityTypeBuilder<PublicRecipeIndex> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.SourceUrl).HasMaxLength(1024).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(256).IsRequired();
        b.Property(x => x.Title).HasMaxLength(256).IsRequired();
        b.Property(x => x.Summary).HasMaxLength(512).IsRequired();
        b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.StepsJson).HasMaxLength(16_384);
        b.Property(x => x.IngredientsJson).HasMaxLength(8_192);
        // One index row per (mode, url); slug lookups are per-mode.
        b.HasIndex(x => new { x.Mode, x.SourceUrl }).IsUnique();
        b.HasIndex(x => new { x.Mode, x.Slug });
    }
}

public class DiscoveryRejectionConfiguration : IEntityTypeConfiguration<DiscoveryRejection>
{
    public void Configure(EntityTypeBuilder<DiscoveryRejection> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.SourceUrl).HasMaxLength(1024).IsRequired();
        b.HasIndex(x => x.SourceUrl);
    }
}

public class DiscoveryRunLogConfiguration : IEntityTypeConfiguration<DiscoveryRunLog>
{
    public void Configure(EntityTypeBuilder<DiscoveryRunLog> b)
    {
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.Day).IsUnique();
    }
}

public class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.UserId).IsUnique();
        b.Property(x => x.StripeCustomerId).HasMaxLength(128);
        b.Property(x => x.StripeSubscriptionId).HasMaxLength(128);
        b.Property(x => x.Plan).HasMaxLength(16);
        b.Property(x => x.Status).HasMaxLength(32);
        b.HasIndex(x => x.StripeSubscriptionId);
    }
}

public class ProcessedWebhookEventConfiguration : IEntityTypeConfiguration<ProcessedWebhookEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedWebhookEvent> b)
    {
        b.HasKey(x => x.EventId);
        b.Property(x => x.EventId).HasMaxLength(256);
    }
}

public class UsageEventConfiguration : IEntityTypeConfiguration<UsageEvent>
{
    public void Configure(EntityTypeBuilder<UsageEvent> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.Metric).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.UserId, x.Metric, x.CreatedAtUtc });
    }
}

public class StockItemConfigurationUpdate : IEntityTypeConfiguration<StockItem>
{
    public void Configure(EntityTypeBuilder<StockItem> b)
    {
        // Barcode + unresolved-name flag (barcode-entry change).
        b.Property(x => x.Barcode).HasMaxLength(20);
        b.HasIndex(x => x.Barcode);
    }
}

public class ProductLookupCacheConfiguration : IEntityTypeConfiguration<ProductLookupCache>
{
    public void Configure(EntityTypeBuilder<ProductLookupCache> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Barcode).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Barcode).IsUnique();
        b.Property(x => x.PayloadJson).HasMaxLength(4_096);
    }
}

public class CustomDietModeConfiguration : IEntityTypeConfiguration<CustomDietMode>
{
    public void Configure(EntityTypeBuilder<CustomDietMode> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(40).IsRequired();
        b.Property(x => x.Version).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.UserId, x.Name }).IsUnique();

        b.HasMany(x => x.Rules)
            .WithOne(r => r.Mode)
            .HasForeignKey(r => r.ModeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class CustomDietRuleConfiguration : IEntityTypeConfiguration<CustomDietRule>
{
    public void Configure(EntityTypeBuilder<CustomDietRule> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Category).HasConversion<string?>(c => c == null ? null : c.ToString(), s => s == null ? null : Enum.Parse<IngredientCategory>(s!)).HasMaxLength(24);
        b.Property(x => x.Reason).HasMaxLength(512).IsRequired();

        b.HasOne(r => r.Ingredient)
            .WithMany()
            .HasForeignKey(r => r.IngredientId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomDietModeVersionConfiguration : IEntityTypeConfiguration<CustomDietModeVersion>
{
    public void Configure(EntityTypeBuilder<CustomDietModeVersion> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Version).HasMaxLength(32).IsRequired();
        b.Property(x => x.RulesJson).HasMaxLength(8_192);
        b.HasIndex(x => new { x.ModeId, x.Version }).IsUnique();
    }
}

public class UnresolvedIngredientNameConfiguration : IEntityTypeConfiguration<UnresolvedIngredientName>
{
    public void Configure(EntityTypeBuilder<UnresolvedIngredientName> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.NormalizedName).HasMaxLength(160).IsRequired();
        b.HasIndex(x => x.NormalizedName).IsUnique();
        b.Property(x => x.ExampleRaw).HasMaxLength(256);
        b.HasIndex(x => new { x.Dismissed, x.HitCount });
    }
}

public class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.UserId).IsUnique();
    }
}

public class EmailLogConfiguration : IEntityTypeConfiguration<EmailLog>
{
    public void Configure(EntityTypeBuilder<EmailLog> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.TemplateKey).HasMaxLength(48).IsRequired();
        b.Property(x => x.ToEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16);
        b.HasIndex(x => new { x.UserId, x.TemplateKey, x.DayMarker }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
    }
}

public class MealPlanConfiguration : IEntityTypeConfiguration<MealPlan>
{
    public void Configure(EntityTypeBuilder<MealPlan> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.RuleSetVersion).HasMaxLength(32);
        b.Property(x => x.ShoppingListJson).HasMaxLength(32_768);
        b.HasIndex(x => new { x.UserId, x.IsActive });

        b.HasMany(x => x.Meals)
            .WithOne(m => m.MealPlan)
            .HasForeignKey(m => m.MealPlanId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PlannedMealConfiguration : IEntityTypeConfiguration<PlannedMeal>
{
    public void Configure(EntityTypeBuilder<PlannedMeal> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.MealPlanId, x.DayIndex, x.Type }).IsUnique();
    }
}

public class ImportJobConfiguration : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.SourceUrl).HasMaxLength(1024).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
    }
}

public class ImportRejectionConfiguration : IEntityTypeConfiguration<ImportRejection>
{
    public void Configure(EntityTypeBuilder<ImportRejection> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        b.Property(x => x.SourceUrl).HasMaxLength(1024).IsRequired();
        b.HasIndex(x => new { x.UserId, x.SourceUrl });
    }
}
