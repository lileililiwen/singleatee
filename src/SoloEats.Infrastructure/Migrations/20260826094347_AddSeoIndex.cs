using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SoloEats.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSeoIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DiscoveryRejections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SourceUrl = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryRejections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiscoveryRunLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    UrlsFetched = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryRunLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PublicRecipeIndex",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SourceUrl = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Slug = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Summary = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    IngredientCount = table.Column<int>(type: "integer", nullable: false),
                    TotalMinutes = table.Column<int>(type: "integer", nullable: false),
                    StepsJson = table.Column<string>(type: "character varying(16384)", maxLength: 16384, nullable: false),
                    IngredientsJson = table.Column<string>(type: "character varying(8192)", maxLength: 8192, nullable: false),
                    RelevanceScore = table.Column<double>(type: "double precision", nullable: false),
                    IndexedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicRecipeIndex", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryRejections_SourceUrl",
                table: "DiscoveryRejections",
                column: "SourceUrl");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryRunLogs_Day",
                table: "DiscoveryRunLogs",
                column: "Day",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicRecipeIndex_Mode_Slug",
                table: "PublicRecipeIndex",
                columns: new[] { "Mode", "Slug" });

            migrationBuilder.CreateIndex(
                name: "IX_PublicRecipeIndex_Mode_SourceUrl",
                table: "PublicRecipeIndex",
                columns: new[] { "Mode", "SourceUrl" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DiscoveryRejections");

            migrationBuilder.DropTable(
                name: "DiscoveryRunLogs");

            migrationBuilder.DropTable(
                name: "PublicRecipeIndex");
        }
    }
}
