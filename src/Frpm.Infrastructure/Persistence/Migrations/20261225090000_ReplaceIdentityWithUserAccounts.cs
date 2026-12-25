using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Frpm.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225090000_ReplaceIdentityWithUserAccounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UserAccounts",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                UserName = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                MustChangePassword = table.Column<bool>(type: "INTEGER", nullable: false),
                SessionVersion = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 1),
                ThemeMode = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false, defaultValue: "auto"),
                ThemePrimaryColor = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false, defaultValue: "#4f46e5"),
                ThemeSecondaryColor = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false, defaultValue: "#52606d"),
                ThemeDarkPrimaryColor = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false, defaultValue: "#6366f1"),
                ThemeDarkSecondaryColor = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false, defaultValue: "#a1a1aa"),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserAccounts", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UserAccounts_NormalizedUserName",
            table: "UserAccounts",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.Sql("""
            INSERT OR IGNORE INTO UserAccounts (
                Id, UserName, NormalizedUserName, PasswordHash, MustChangePassword, SessionVersion,
                ThemeMode, ThemePrimaryColor, ThemeSecondaryColor, ThemeDarkPrimaryColor, ThemeDarkSecondaryColor, UpdatedAt
            )
            SELECT
                Id,
                COALESCE(UserName, Id),
                UPPER(COALESCE(NormalizedUserName, UserName, Id)),
                PasswordHash,
                MustChangePassword,
                1,
                COALESCE(ThemeMode, 'auto'),
                COALESCE(ThemePrimaryColor, '#4f46e5'),
                COALESCE(ThemeSecondaryColor, '#52606d'),
                COALESCE(ThemeDarkPrimaryColor, '#6366f1'),
                COALESCE(ThemeDarkSecondaryColor, '#a1a1aa'),
                CURRENT_TIMESTAMP
            FROM AspNetUsers;
            """);

        migrationBuilder.DropTable(name: "AspNetRoleClaims");
        migrationBuilder.DropTable(name: "AspNetUserClaims");
        migrationBuilder.DropTable(name: "AspNetUserLogins");
        migrationBuilder.DropTable(name: "AspNetUserPasskeys");
        migrationBuilder.DropTable(name: "AspNetUserRoles");
        migrationBuilder.DropTable(name: "AspNetUserTokens");
        migrationBuilder.DropTable(name: "AspNetRoles");
        migrationBuilder.DropTable(name: "AspNetUsers");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "UserAccounts");
    }
}
