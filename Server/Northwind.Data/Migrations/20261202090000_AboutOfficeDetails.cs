using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <summary>افزودنِ نشانیِ دفتر و تصویرِ نقشه به تنظیماتِ سایت.</summary>
    public partial class AboutOfficeDetails : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OfficeAddress",
                schema: "dbo",
                table: "SiteSettings",
                type: "nvarchar(600)",
                maxLength: 600,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OfficeMapUrl",
                schema: "dbo",
                table: "SiteSettings",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OfficeAddress",
                schema: "dbo",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "OfficeMapUrl",
                schema: "dbo",
                table: "SiteSettings");
        }
    }
}
