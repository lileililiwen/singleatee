using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SoloEats.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomDietModes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomModeId",
                table: "DietProfiles",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CustomDietModes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomDietModes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CustomDietModeVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModeId = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RulesJson = table.Column<string>(type: "character varying(8192)", maxLength: 8192, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomDietModeVersions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CustomDietRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModeId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IngredientId = table.Column<int>(type: "integer", nullable: true),
                    Category = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    ThresholdGrams = table.Column<double>(type: "double precision", nullable: true),
                    Reason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomDietRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomDietRules_CustomDietModes_ModeId",
                        column: x => x.ModeId,
                        principalTable: "CustomDietModes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CustomDietRules_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomDietModes_UserId_Name",
                table: "CustomDietModes",
                columns: new[] { "UserId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomDietModeVersions_ModeId_Version",
                table: "CustomDietModeVersions",
                columns: new[] { "ModeId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomDietRules_IngredientId",
                table: "CustomDietRules",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomDietRules_ModeId",
                table: "CustomDietRules",
                column: "ModeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomDietModeVersions");

            migrationBuilder.DropTable(
                name: "CustomDietRules");

            migrationBuilder.DropTable(
                name: "CustomDietModes");

            migrationBuilder.DropColumn(
                name: "CustomModeId",
                table: "DietProfiles");
        }
    }
}
