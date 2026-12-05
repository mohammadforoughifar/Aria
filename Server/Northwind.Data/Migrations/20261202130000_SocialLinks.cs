using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace Northwind.Data.Migrations;

public partial class SocialLinks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.AddColumn<string>(
        name: "SocialLinksJson", schema: "dbo", table: "SiteSettings", type: "nvarchar(max)", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(
        name: "SocialLinksJson", schema: "dbo", table: "SiteSettings");
}
