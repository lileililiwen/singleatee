using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SoloEats.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSnacksAndSides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IncludeSnacks",
                table: "MealPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IncludeSnacks",
                table: "MealPlans");
        }
    }
}
