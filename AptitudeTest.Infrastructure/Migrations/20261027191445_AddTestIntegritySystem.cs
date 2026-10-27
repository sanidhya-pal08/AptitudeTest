using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTestIntegritySystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BlockCopyPaste",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "DetectTabSwitch",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableIntegrityChecks",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IntegrityDisqualified",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MaxWarnings",
                table: "Tests",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<bool>(
                name: "RequireFullscreen",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmissionReason",
                table: "Tests",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.AddColumn<int>(
                name: "WarningCount",
                table: "Tests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "TestIntegrityEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TimeSpentAwaySeconds = table.Column<double>(type: "float", nullable: true),
                    WarningNumber = table.Column<int>(type: "int", nullable: false),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestIntegrityEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestIntegrityEvents_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestIntegrityEvents_TestId",
                table: "TestIntegrityEvents",
                column: "TestId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TestIntegrityEvents");

            migrationBuilder.DropColumn(
                name: "BlockCopyPaste",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "DetectTabSwitch",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "EnableIntegrityChecks",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "IntegrityDisqualified",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "MaxWarnings",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "RequireFullscreen",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "SubmissionReason",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "WarningCount",
                table: "Tests");
        }
    }
}
