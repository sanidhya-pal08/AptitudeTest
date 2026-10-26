using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTimedAssessmentAndAutosave : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CurrentAnswersJson",
                table: "Tests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineUtc",
                table: "Tests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAutoSubmitted",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "Tests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TimeLimitMinutes",
                table: "Tests",
                type: "int",
                nullable: false,
                defaultValue: 45);

            migrationBuilder.AlterColumn<bool>(
                name: "Status",
                table: "Questions",
                type: "bit",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CurrentAnswersJson",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "DeadlineUtc",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "IsAutoSubmitted",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "TimeLimitMinutes",
                table: "Tests");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "Questions",
                type: "int",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit");
        }
    }
}
