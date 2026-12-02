using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProductPlatforms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Platforms",
                schema: "dbo",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 0);

            /* پرکردنِ ستونِ تازه از متنِ قدیمیِ Platform (دورِ ۵۸):
               ویندوز=۱، وب=۲، اندروید=۴، iOS=۸ — و «All» یا «همه» یعنی ۱۵.
               ردیفی که هیچ‌چیز تشخیص داده نشود، ویندوز می‌ماند (رفتارِ قبلیِ
               سایت). برچسبِ نمایش هم در خواندن از همین پرچم‌ها ساخته می‌شود،
               پس نیازی به بازنویسیِ ستونِ متنی نیست. */
            migrationBuilder.Sql("""
                UPDATE [dbo].[Products] SET [Platforms] =
                    (CASE WHEN [Platform] LIKE N'%ویندوز%' OR LOWER([Platform]) LIKE '%windows%' THEN 1 ELSE 0 END)
                  | (CASE WHEN [Platform] LIKE N'%وب%'     OR LOWER([Platform]) LIKE '%web%'     THEN 2 ELSE 0 END)
                  | (CASE WHEN [Platform] LIKE N'%اندروید%' OR LOWER([Platform]) LIKE '%android%' THEN 4 ELSE 0 END)
                  | (CASE WHEN LOWER([Platform]) LIKE '%ios%' THEN 8 ELSE 0 END);
                """);

            migrationBuilder.Sql("""
                UPDATE [dbo].[Products] SET [Platforms] = 15
                WHERE LOWER([Platform]) LIKE '%all%' OR [Platform] LIKE N'%همه%';
                """);

            migrationBuilder.Sql("""
                UPDATE [dbo].[Products] SET [Platforms] = 1 WHERE [Platforms] = 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Platforms",
                schema: "dbo",
                table: "Products");
        }
    }
}
