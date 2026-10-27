using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewFlagAndRandomizationSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FlaggedQuestionIdsJson",
                table: "Tests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OptionOrdersJson",
                table: "Tests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuestionOrderJson",
                table: "Tests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleOptions",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleQuestions",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "LockOptionOrder",
                table: "Questions",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FlaggedQuestionIdsJson",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "OptionOrdersJson",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "QuestionOrderJson",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "ShuffleOptions",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "ShuffleQuestions",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "LockOptionOrder",
                table: "Questions");
        }
    }
}
