using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoryCountsAndDifficultyPercentages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CategoryCountsJson",
                table: "TestConfigurations",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "EasyPercentage",
                table: "TestConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "HardPercentage",
                table: "TestConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MediumPercentage",
                table: "TestConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CategoryCountsJson",
                table: "TestConfigurations");

            migrationBuilder.DropColumn(
                name: "EasyPercentage",
                table: "TestConfigurations");

            migrationBuilder.DropColumn(
                name: "HardPercentage",
                table: "TestConfigurations");

            migrationBuilder.DropColumn(
                name: "MediumPercentage",
                table: "TestConfigurations");
        }
    }
}
