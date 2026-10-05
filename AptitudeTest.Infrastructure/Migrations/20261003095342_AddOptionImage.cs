using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOptionImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageUrl",
                table: "QuestionOptions",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImageUrl",
                table: "QuestionOptions");
        }
    }
}
