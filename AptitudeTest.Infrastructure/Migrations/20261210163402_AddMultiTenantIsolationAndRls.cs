using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AptitudeTest.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiTenantIsolationAndRls : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "EmailIndex",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "UserNameIndex",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "Tests",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "TestQuestions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "TestIntegrityEvents",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "TestConfigurations",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "QuestionStatsByCategory",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "QuestionStatsByCategory",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "Questions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "SubTopic",
                table: "Questions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "Questions",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "QuestionOptions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "CandidateProfiles",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "AspNetUsers",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "AdminProfiles",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "AdminActivityLogs",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateTable(
                name: "Tenants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LegacyAlias = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    UseSharedQuestionBank = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MaxUsers = table.Column<int>(type: "int", nullable: true),
                    StorageQuotaMb = table.Column<int>(type: "int", nullable: false, defaultValue: 500),
                    StorageUsedBytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    BrandingJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenants", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tests_TenantId_UserId_Status_CompletedAt",
                table: "Tests",
                columns: new[] { "TenantId", "UserId", "Status", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TestQuestions_TenantId_TestId_QuestionId",
                table: "TestQuestions",
                columns: new[] { "TenantId", "TestId", "QuestionId" });

            migrationBuilder.CreateIndex(
                name: "IX_TestIntegrityEvents_TenantId_TestId_TimestampUtc",
                table: "TestIntegrityEvents",
                columns: new[] { "TenantId", "TestId", "TimestampUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TestConfigurations_TenantId_CandidateUserId_GeneratedTestId",
                table: "TestConfigurations",
                columns: new[] { "TenantId", "CandidateUserId", "GeneratedTestId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionStatsByCategory_TenantId_CandidateProfileUserId_Category",
                table: "QuestionStatsByCategory",
                columns: new[] { "TenantId", "CandidateProfileUserId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_Status_Difficulty_Category_SubTopic",
                table: "Questions",
                columns: new[] { "TenantId", "Status", "Difficulty", "Category", "SubTopic" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionOptions_TenantId_QuestionId_DisplayOrder",
                table: "QuestionOptions",
                columns: new[] { "TenantId", "QuestionId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_CandidateProfiles_TenantId_Points_Accuracy",
                table: "CandidateProfiles",
                columns: new[] { "TenantId", "Points", "Accuracy" });

            migrationBuilder.CreateIndex(
                name: "IX_CandidateProfiles_TenantId_UserId",
                table: "CandidateProfiles",
                columns: new[] { "TenantId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_TenantId_NormalizedEmail",
                table: "AspNetUsers",
                columns: new[] { "TenantId", "NormalizedEmail" },
                unique: true,
                filter: "[NormalizedEmail] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_TenantId_NormalizedUserName",
                table: "AspNetUsers",
                columns: new[] { "TenantId", "NormalizedUserName" },
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AdminProfiles_TenantId_UserId",
                table: "AdminProfiles",
                columns: new[] { "TenantId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminActivityLogs_TenantId_Timestamp",
                table: "AdminActivityLogs",
                columns: new[] { "TenantId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_LegacyAlias",
                table: "Tenants",
                column: "LegacyAlias");

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Slug",
                table: "Tenants",
                column: "Slug",
                unique: true);

            // 1. Rename legacy 'Admin' role -> 'TenantAdmin' and ensure 'SuperAdmin' exists
            migrationBuilder.Sql(@"
UPDATE AspNetRoles
SET Name = N'TenantAdmin', NormalizedName = N'TENANTADMIN'
WHERE NormalizedName = N'ADMIN'
  AND NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = N'TENANTADMIN');

IF NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = N'SUPERADMIN')
BEGIN
    INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
    VALUES (NEWID(), N'SuperAdmin', N'SUPERADMIN', CONVERT(nvarchar(36), NEWID()));
END

IF NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = N'CANDIDATE')
BEGIN
    INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
    VALUES (NEWID(), N'Candidate', N'CANDIDATE', CONVERT(nvarchar(36), NEWID()));
END
");

            // 2. Seed master Tenants catalog from default + all existing distinct TenantIds
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM Tenants WHERE Slug = N'default')
BEGIN
    INSERT INTO Tenants (Id, Slug, LegacyAlias, Name, IsActive, UseSharedQuestionBank, MaxUsers, StorageQuotaMb, StorageUsedBytes, CreatedAtUtc)
    VALUES (NEWID(), N'default', N'DefaultTenant', N'Default Organization', 1, 1, NULL, 500, 0, GETUTCDATE());
END

;WITH RawTenants AS (
    SELECT DISTINCT LTRIM(RTRIM(TenantId)) AS RawTid FROM AspNetUsers
    UNION SELECT DISTINCT LTRIM(RTRIM(TenantId)) FROM Tests
    UNION SELECT DISTINCT LTRIM(RTRIM(TenantId)) FROM TestConfigurations
    UNION SELECT DISTINCT LTRIM(RTRIM(TenantId)) FROM CandidateProfiles
    UNION SELECT DISTINCT LTRIM(RTRIM(TenantId)) FROM AdminProfiles
)
INSERT INTO Tenants (Id, Slug, LegacyAlias, Name, IsActive, UseSharedQuestionBank, MaxUsers, StorageQuotaMb, StorageUsedBytes, CreatedAtUtc)
SELECT
    NEWID(),
    LOWER(rt.RawTid),
    rt.RawTid,
    rt.RawTid,
    1,
    1,
    NULL,
    500,
    0,
    GETUTCDATE()
FROM RawTenants rt
WHERE rt.RawTid <> N''
  AND rt.RawTid NOT IN (N'DefaultTenant', N'default', N'GLOBAL', N'PLATFORM')
  AND NOT EXISTS (SELECT 1 FROM Tenants t WHERE t.Slug = LOWER(rt.RawTid));
");

            // 3. Migrate starter/library Questions & QuestionOptions to 'GLOBAL' in-place (preserving Guid PKs and TestQuestions FKs)
            migrationBuilder.Sql(@"
UPDATE Questions
SET TenantId = N'GLOBAL'
WHERE TenantId IN (N'DefaultTenant', N'');

UPDATE QuestionOptions
SET TenantId = N'GLOBAL'
WHERE TenantId IN (N'DefaultTenant', N'');

UPDATE Questions
SET ImageUrls = REPLACE(ImageUrls, N'/uploads/images/', N'/uploads/tenants/global/images/')
WHERE ImageUrls LIKE N'%/uploads/images/%';

UPDATE QuestionOptions
SET ImageUrl = REPLACE(ImageUrl, N'/uploads/images/', N'/uploads/tenants/global/images/')
WHERE ImageUrl LIKE N'%/uploads/images/%';
");

            // 4. Normalize TenantId strings across all tenant-scoped tables
            migrationBuilder.Sql(@"
UPDATE AspNetUsers
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' WHEN TenantId = N'PLATFORM' THEN N'PLATFORM' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE CandidateProfiles
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE AdminProfiles
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE AdminActivityLogs
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE Tests
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE TestQuestions
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE TestConfigurations
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE TestIntegrityEvents
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE QuestionStatsByCategory
SET TenantId = CASE WHEN TenantId IN (N'DefaultTenant', N'') THEN N'default' ELSE LOWER(LTRIM(RTRIM(TenantId))) END;

UPDATE Questions
SET TenantId = LOWER(LTRIM(RTRIM(TenantId)))
WHERE TenantId <> N'GLOBAL';

UPDATE QuestionOptions
SET TenantId = LOWER(LTRIM(RTRIM(TenantId)))
WHERE TenantId <> N'GLOBAL';
");

            // 5. SQL Server Row-Level Security (RLS) Policy backed by SESSION_CONTEXT
            migrationBuilder.Sql(@"IF SCHEMA_ID(N'Security') IS NULL EXEC(N'CREATE SCHEMA [Security]');");

            migrationBuilder.Sql(@"
CREATE OR ALTER FUNCTION Security.fn_TenantStrictPredicate(@TenantId nvarchar(64))
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN SELECT 1 AS fn_access_result
WHERE @TenantId = CONVERT(nvarchar(64), SESSION_CONTEXT(N'TenantId'))
   OR CONVERT(bit, SESSION_CONTEXT(N'IsPlatformBypass')) = 1;
");

            migrationBuilder.Sql(@"
CREATE OR ALTER FUNCTION Security.fn_TenantSharedReadPredicate(@TenantId nvarchar(64))
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN SELECT 1 AS fn_access_result
WHERE @TenantId = CONVERT(nvarchar(64), SESSION_CONTEXT(N'TenantId'))
   OR CONVERT(bit, SESSION_CONTEXT(N'IsPlatformBypass')) = 1
   OR (CONVERT(bit, SESSION_CONTEXT(N'AllowGlobal')) = 1 AND @TenantId = N'GLOBAL');
");

            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantIsolationPolicy' AND schema_id = SCHEMA_ID(N'Security'))
    DROP SECURITY POLICY Security.TenantIsolationPolicy;

CREATE SECURITY POLICY Security.TenantIsolationPolicy
    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AspNetUsers,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AspNetUsers AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AspNetUsers BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AspNetUsers AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AspNetUsers BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.CandidateProfiles,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.CandidateProfiles AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.CandidateProfiles BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.CandidateProfiles AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.CandidateProfiles BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminProfiles,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminProfiles AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminProfiles BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminProfiles AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminProfiles BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminActivityLogs,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminActivityLogs AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminActivityLogs BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminActivityLogs AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.AdminActivityLogs BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Tests,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Tests AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Tests BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Tests AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Tests BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestConfigurations,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestConfigurations AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestConfigurations BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestConfigurations AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestConfigurations BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestQuestions,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestQuestions AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestQuestions BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestQuestions AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestQuestions BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestIntegrityEvents,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestIntegrityEvents AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestIntegrityEvents BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestIntegrityEvents AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.TestIntegrityEvents BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionStatsByCategory,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionStatsByCategory AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionStatsByCategory BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionStatsByCategory AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionStatsByCategory BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantSharedReadPredicate(TenantId) ON dbo.Questions,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Questions AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Questions BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Questions AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.Questions BEFORE DELETE,

    ADD FILTER PREDICATE Security.fn_TenantSharedReadPredicate(TenantId) ON dbo.QuestionOptions,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionOptions AFTER INSERT,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionOptions BEFORE UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionOptions AFTER UPDATE,
    ADD BLOCK PREDICATE Security.fn_TenantStrictPredicate(TenantId) ON dbo.QuestionOptions BEFORE DELETE
WITH (STATE = ON);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantIsolationPolicy' AND schema_id = SCHEMA_ID(N'Security'))
    DROP SECURITY POLICY Security.TenantIsolationPolicy;
IF OBJECT_ID(N'Security.fn_TenantSharedReadPredicate', N'IF') IS NOT NULL
    DROP FUNCTION Security.fn_TenantSharedReadPredicate;
IF OBJECT_ID(N'Security.fn_TenantStrictPredicate', N'IF') IS NOT NULL
    DROP FUNCTION Security.fn_TenantStrictPredicate;
");
            migrationBuilder.DropTable(
                name: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_Tests_TenantId_UserId_Status_CompletedAt",
                table: "Tests");

            migrationBuilder.DropIndex(
                name: "IX_TestQuestions_TenantId_TestId_QuestionId",
                table: "TestQuestions");

            migrationBuilder.DropIndex(
                name: "IX_TestIntegrityEvents_TenantId_TestId_TimestampUtc",
                table: "TestIntegrityEvents");

            migrationBuilder.DropIndex(
                name: "IX_TestConfigurations_TenantId_CandidateUserId_GeneratedTestId",
                table: "TestConfigurations");

            migrationBuilder.DropIndex(
                name: "IX_QuestionStatsByCategory_TenantId_CandidateProfileUserId_Category",
                table: "QuestionStatsByCategory");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_Status_Difficulty_Category_SubTopic",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_QuestionOptions_TenantId_QuestionId_DisplayOrder",
                table: "QuestionOptions");

            migrationBuilder.DropIndex(
                name: "IX_CandidateProfiles_TenantId_Points_Accuracy",
                table: "CandidateProfiles");

            migrationBuilder.DropIndex(
                name: "IX_CandidateProfiles_TenantId_UserId",
                table: "CandidateProfiles");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_TenantId_NormalizedEmail",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_TenantId_NormalizedUserName",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AdminProfiles_TenantId_UserId",
                table: "AdminProfiles");

            migrationBuilder.DropIndex(
                name: "IX_AdminActivityLogs_TenantId_Timestamp",
                table: "AdminActivityLogs");

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "Tests",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "TestQuestions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "TestIntegrityEvents",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "TestConfigurations",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "QuestionStatsByCategory",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "QuestionStatsByCategory",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "Questions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "SubTopic",
                table: "Questions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "Questions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "QuestionOptions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "CandidateProfiles",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "AspNetUsers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "AdminProfiles",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "TenantId",
                table: "AdminActivityLogs",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");
        }
    }
}
