using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SoloEats.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UnresolvedIngredientNames",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NormalizedName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ExampleRaw = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    HitCount = table.Column<int>(type: "integer", nullable: false),
                    FirstSeenUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastSeenUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Dismissed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnresolvedIngredientNames", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UnresolvedIngredientNames_Dismissed_HitCount",
                table: "UnresolvedIngredientNames",
                columns: new[] { "Dismissed", "HitCount" });

            migrationBuilder.CreateIndex(
                name: "IX_UnresolvedIngredientNames_NormalizedName",
                table: "UnresolvedIngredientNames",
                column: "NormalizedName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UnresolvedIngredientNames");
        }
    }
}
