using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SoloEats.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBarcodeEntry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                table: "StockItems",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsUnresolvedName",
                table: "StockItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ProductLookupCaches",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Barcode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PayloadJson = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    FetchedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductLookupCaches", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_Barcode",
                table: "StockItems",
                column: "Barcode");

            migrationBuilder.CreateIndex(
                name: "IX_ProductLookupCaches_Barcode",
                table: "ProductLookupCaches",
                column: "Barcode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductLookupCaches");

            migrationBuilder.DropIndex(
                name: "IX_StockItems_Barcode",
                table: "StockItems");

            migrationBuilder.DropColumn(
                name: "Barcode",
                table: "StockItems");

            migrationBuilder.DropColumn(
                name: "IsUnresolvedName",
                table: "StockItems");
        }
    }
}
