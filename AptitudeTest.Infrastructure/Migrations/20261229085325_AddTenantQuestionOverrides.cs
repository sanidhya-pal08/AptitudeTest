using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantQuestionOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDeletedOverride",
                table: "Questions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentGlobalQuestionId",
                table: "Questions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_ParentGlobalQuestionId",
                table: "Questions",
                columns: new[] { "TenantId", "ParentGlobalQuestionId" },
                unique: true,
                filter: "[ParentGlobalQuestionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_ParentGlobalQuestionId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "IsDeletedOverride",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "ParentGlobalQuestionId",
                table: "Questions");
        }
    }
}
