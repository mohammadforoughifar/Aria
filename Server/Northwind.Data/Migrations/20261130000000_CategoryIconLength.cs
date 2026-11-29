using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <summary>
    /// طولِ ستونِ Icon در جدولِ دسته‌بندی‌ها از ۶۴ به ۴۰۰ نویسه افزایش می‌یابد
    /// تا علاوه بر کلیدِ آیکون‌هایِ موشنی و خطی، نشانیِ فایل‌هایِ آپلودشدهٔ
    /// آیکون (/files/...) هم در آن جا شود.
    /// </summary>
    public partial class CategoryIconLength : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Icon",
                schema: "dbo",
                table: "Categories",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Icon",
                schema: "dbo",
                table: "Categories",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(400)",
                oldMaxLength: 400);
        }
    }
}
