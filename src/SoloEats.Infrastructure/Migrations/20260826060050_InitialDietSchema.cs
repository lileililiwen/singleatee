using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SoloEats.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialDietSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DietRuleSets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DietRuleSets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ingredients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CanonicalName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Category = table.Column<int>(type: "integer", nullable: false),
                    KcalPer100g = table.Column<double>(type: "double precision", nullable: true),
                    ProteinPer100g = table.Column<double>(type: "double precision", nullable: true),
                    CarbsPer100g = table.Column<double>(type: "double precision", nullable: true),
                    FatPer100g = table.Column<double>(type: "double precision", nullable: true),
                    Fodmap = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FodmapSafeGrams = table.Column<double>(type: "double precision", nullable: true),
                    IsCountable = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ingredients", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MacroPreferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RuleSetId = table.Column<int>(type: "integer", nullable: false),
                    CarbsMinPct = table.Column<double>(type: "double precision", nullable: false),
                    CarbsMaxPct = table.Column<double>(type: "double precision", nullable: false),
                    FatMinPct = table.Column<double>(type: "double precision", nullable: false),
                    FatMaxPct = table.Column<double>(type: "double precision", nullable: false),
                    ProteinMinPct = table.Column<double>(type: "double precision", nullable: false),
                    ProteinMaxPct = table.Column<double>(type: "double precision", nullable: false),
                    TolerancePct = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MacroPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MacroPreferences_DietRuleSets_RuleSetId",
                        column: x => x.RuleSetId,
                        principalTable: "DietRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DietRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RuleSetId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IngredientId = table.Column<int>(type: "integer", nullable: true),
                    Category = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    ThresholdGrams = table.Column<double>(type: "double precision", nullable: true),
                    Reason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DietRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DietRules_DietRuleSets_RuleSetId",
                        column: x => x.RuleSetId,
                        principalTable: "DietRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DietRules_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "IngredientAliases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IngredientId = table.Column<int>(type: "integer", nullable: false),
                    Normalized = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngredientAliases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IngredientAliases_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DietRules_IngredientId",
                table: "DietRules",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_DietRules_RuleSetId_Kind",
                table: "DietRules",
                columns: new[] { "RuleSetId", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_DietRuleSets_Mode_IsActive",
                table: "DietRuleSets",
                columns: new[] { "Mode", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_DietRuleSets_Mode_Version",
                table: "DietRuleSets",
                columns: new[] { "Mode", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IngredientAliases_IngredientId",
                table: "IngredientAliases",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_IngredientAliases_Normalized",
                table: "IngredientAliases",
                column: "Normalized",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ingredients_CanonicalName",
                table: "Ingredients",
                column: "CanonicalName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MacroPreferences_RuleSetId",
                table: "MacroPreferences",
                column: "RuleSetId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DietRules");

            migrationBuilder.DropTable(
                name: "IngredientAliases");

            migrationBuilder.DropTable(
                name: "MacroPreferences");

            migrationBuilder.DropTable(
                name: "Ingredients");

            migrationBuilder.DropTable(
                name: "DietRuleSets");
        }
    }
}
