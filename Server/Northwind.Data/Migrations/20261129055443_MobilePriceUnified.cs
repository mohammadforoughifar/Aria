using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <summary>
    /// اندروید و iOS از دو افزونهٔ جدا به **یک افزونهٔ «نسخهٔ موبایل»** تبدیل شدند:
    /// یک قیمت برایِ هر دو پلتفرم و یک انتخاب.
    ///
    /// <para>
    /// دادهٔ موجود از دست نمی‌رود: قیمتِ موبایلِ هر دسته از **بیشترِ** دو قیمتِ
    /// قبلی پر می‌شود (نه جمعِ آن‌ها) — یعنی مشتری برایِ یک قیمت، هر دو پلتفرم را
    /// می‌گیرد. ردیف‌هایِ سبد و سفارش هم اگر هر یک از دو پرچم را داشتند،
    /// «موبایل» علامت می‌خورند.
    /// </para>
    /// </summary>
    public partial class MobilePriceUnified : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            /* ---------- ۱. دسته‌ها: یک قیمت به‌جایِ دو ---------- */
            migrationBuilder.AddColumn<decimal>(
                name: "PriceMobileToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql(
                """
                UPDATE [dbo].[Categories]
                   SET [PriceMobileToman] =
                       CASE WHEN [PriceAndroidToman] > [PriceIosToman]
                            THEN [PriceAndroidToman] ELSE [PriceIosToman] END;
                """);

            migrationBuilder.DropColumn(name: "PriceAndroidToman", schema: "dbo", table: "Categories");
            migrationBuilder.DropColumn(name: "PriceIosToman", schema: "dbo", table: "Categories");

            /* ---------- ۲. سبد: یک پرچم به‌جایِ دو ---------- */
            migrationBuilder.AddColumn<bool>(
                name: "IncludeMobile",
                schema: "dbo",
                table: "CartItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """
                UPDATE [dbo].[CartItems]
                   SET [IncludeMobile] = CASE WHEN [IncludeAndroid] = 1 OR [IncludeIos] = 1
                                              THEN 1 ELSE 0 END;
                """);

            migrationBuilder.DropColumn(name: "IncludeAndroid", schema: "dbo", table: "CartItems");
            migrationBuilder.DropColumn(name: "IncludeIos", schema: "dbo", table: "CartItems");

            /* ---------- ۳. ردیف‌هایِ سفارش ---------- */
            migrationBuilder.AddColumn<bool>(
                name: "IncludeMobile",
                schema: "dbo",
                table: "OrderItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """
                UPDATE [dbo].[OrderItems]
                   SET [IncludeMobile] = CASE WHEN [IncludeAndroid] = 1 OR [IncludeIos] = 1
                                              THEN 1 ELSE 0 END;
                """);

            migrationBuilder.DropColumn(name: "IncludeAndroid", schema: "dbo", table: "OrderItems");
            migrationBuilder.DropColumn(name: "IncludeIos", schema: "dbo", table: "OrderItems");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            /* بازگشت: یک قیمت به دو قیمت (هر دو برابرِ همان قیمتِ موبایل) و
               پرچمِ موبایل به «iOS» (اندروید خاموش).                              */

            migrationBuilder.AddColumn<decimal>(
                name: "PriceAndroidToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceIosToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql(
                """
                UPDATE [dbo].[Categories]
                   SET [PriceIosToman] = [PriceMobileToman],
                       [PriceAndroidToman] = [PriceMobileToman];
                """);

            migrationBuilder.DropColumn(name: "PriceMobileToman", schema: "dbo", table: "Categories");

            foreach (var table in new[] { "CartItems", "OrderItems" })
            {
                migrationBuilder.AddColumn<bool>(
                    name: "IncludeAndroid",
                    schema: "dbo",
                    table: table,
                    type: "bit",
                    nullable: false,
                    defaultValue: false);

                migrationBuilder.AddColumn<bool>(
                    name: "IncludeIos",
                    schema: "dbo",
                    table: table,
                    type: "bit",
                    nullable: false,
                    defaultValue: false);

                migrationBuilder.Sql(
                    $"""
                     UPDATE [dbo].[{table}] SET [IncludeIos] = [IncludeMobile];
                     """);

                migrationBuilder.DropColumn(name: "IncludeMobile", schema: "dbo", table: table);
            }
        }
    }
}
