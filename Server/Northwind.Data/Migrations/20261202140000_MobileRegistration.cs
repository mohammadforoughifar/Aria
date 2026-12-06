using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace Northwind.Data.Migrations;

public partial class MobileRegistration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "UX_Users_Email", schema: "dbo", table: "Users");
        migrationBuilder.AlterColumn<string>(name: "Email", schema: "dbo", table: "Users", type: "nvarchar(256)", maxLength: 256,
            nullable: true, oldClrType: typeof(string), oldType: "nvarchar(256)", oldMaxLength: 256);
        migrationBuilder.AddColumn<string>(name: "VerifiedPhone", schema: "dbo", table: "Users", type: "nvarchar(11)", maxLength: 11, nullable: true);
        migrationBuilder.CreateIndex(name: "UX_Users_Email", schema: "dbo", table: "Users", column: "Email", unique: true, filter: "[Email] IS NOT NULL");
        migrationBuilder.CreateIndex(name: "UX_Users_VerifiedPhone", schema: "dbo", table: "Users", column: "VerifiedPhone", unique: true, filter: "[VerifiedPhone] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Never silently replace missing emails with empty strings during a downgrade.
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [dbo].[Users] WHERE [Email] IS NULL) THROW 50000, 'Assign an email to every user before rolling back MobileRegistration.', 1;");
        migrationBuilder.DropIndex(name: "UX_Users_VerifiedPhone", schema: "dbo", table: "Users");
        migrationBuilder.DropIndex(name: "UX_Users_Email", schema: "dbo", table: "Users");
        migrationBuilder.DropColumn(name: "VerifiedPhone", schema: "dbo", table: "Users");
        migrationBuilder.AlterColumn<string>(name: "Email", schema: "dbo", table: "Users", type: "nvarchar(256)", maxLength: 256,
            nullable: false, oldClrType: typeof(string), oldType: "nvarchar(256)", oldMaxLength: 256, oldNullable: true);
        migrationBuilder.CreateIndex(name: "UX_Users_Email", schema: "dbo", table: "Users", column: "Email", unique: true);
    }
}
