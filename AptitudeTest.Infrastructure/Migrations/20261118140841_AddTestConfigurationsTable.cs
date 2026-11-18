using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTestConfigurationsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TestConfigurationId",
                table: "Tests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TestConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CandidateUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByAdminUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    TotalQuestions = table.Column<int>(type: "int", nullable: false),
                    EasyCount = table.Column<int>(type: "int", nullable: false),
                    MediumCount = table.Column<int>(type: "int", nullable: false),
                    HardCount = table.Column<int>(type: "int", nullable: false),
                    TopicsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TimeLimitMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 45),
                    NegativeMarkingEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ShuffleQuestions = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ShuffleOptions = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EnableIntegrityChecks = table.Column<bool>(type: "bit", nullable: false),
                    DetectTabSwitch = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    BlockCopyPaste = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RequireFullscreen = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MaxWarnings = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    GeneratedTestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestConfigurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestConfigurations_CandidateProfiles_CandidateUserId",
                        column: x => x.CandidateUserId,
                        principalTable: "CandidateProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TestConfigurations_Tests_GeneratedTestId",
                        column: x => x.GeneratedTestId,
                        principalTable: "Tests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestConfigurations_CandidateUserId",
                table: "TestConfigurations",
                column: "CandidateUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TestConfigurations_GeneratedTestId",
                table: "TestConfigurations",
                column: "GeneratedTestId",
                unique: true,
                filter: "[GeneratedTestId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TestConfigurations");

            migrationBuilder.DropColumn(
                name: "TestConfigurationId",
                table: "Tests");
        }
    }
}
