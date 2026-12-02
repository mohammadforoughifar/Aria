using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <summary>
    /// دورِ ۶۲ — تفکیکِ قیمتِ <b>اندروید</b> و <b>iOS</b>.
    ///
    /// <para>
    /// تا دورِ ۱۶ یک «نسخهٔ موبایل» با یک قیمت برایِ هر دو پلتفرم فروخته می‌شد.
    /// از این پس دسته دو قیمتِ مستقل دارد و سبد/سفارش هم دو پرچمِ جدا؛ مشتری
    /// می‌تواند هر کدام را جدا بخرد.
    /// </para>
    ///
    /// <para>
    /// دادهٔ موجود دست‌نخورده می‌ماند: قیمتِ واحدِ قبلی به <b>هر دو</b> سکو
    /// داده می‌شود (نه تقسیم) و پرچمِ «موبایل»ِ قبلی برایِ هر دو سکو روشن
    /// می‌شود — همان چیزی که مدیر با «هر دو = قیمتِ فعلی» خواست. اگر بخواهد
    /// تفاوت بگذارد، از پنلِ دسته‌بندی‌ها قیمتِ هر سکو را جدا تنظیم می‌کند.
    /// </para>
    /// </summary>
    public partial class SplitMobilePlatformPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            /* ---------- ۱. دسته‌ها: یک قیمت → دو قیمت ---------- */

            // ستونِ قدیمی «قیمتِ موبایل» به «قیمتِ iOS» تغییرِ نام می‌دهد (داده حفظ می‌شود)
            migrationBuilder.RenameColumn(
                name: "PriceMobileToman",
                schema: "dbo",
                table: "Categories",
                newName: "PriceIosToman");

            migrationBuilder.AddColumn<decimal>(
                name: "PriceAndroidToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // قیمتِ اندروید با همان مقدارِ قبلی شروع می‌شود تا هیچ دسته‌ای «رایگان» نشود
            migrationBuilder.Sql(
                """
                UPDATE [dbo].[Categories]
                   SET [PriceAndroidToman] = [PriceIosToman];
                """);

            /* ---------- ۲. سبد و سفارش: یک پرچم → دو پرچم ---------- */

            foreach (var table in new[] { "CartItems", "OrderItems" })
            {
                migrationBuilder.RenameColumn(
                    name: "IncludeMobile",
                    schema: "dbo",
                    table: table,
                    newName: "IncludeIos");

                migrationBuilder.AddColumn<bool>(
                    name: "IncludeAndroid",
                    schema: "dbo",
                    table: table,
                    type: "bit",
                    nullable: false,
                    defaultValue: false);

                // هر کسی «موبایل» خریده بود، هر دو سکو را گرفته بود؛ همان می‌ماند
                migrationBuilder.Sql(
                    $"""
                     UPDATE [dbo].[{table}]
                        SET [IncludeAndroid] = [IncludeIos];
                     """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            /* بازگشت به تک‌قیمتی: قیمتِ موبایل = بیشترِ دو قیمت (تا هیچ سکویی
               ارزان‌تر از قبل نشود) و پرچمِ موبایل اگر هر یک از دو سکو روشن بود. */

            migrationBuilder.Sql(
                """
                UPDATE [dbo].[Categories]
                   SET [PriceIosToman] =
                       CASE WHEN [PriceAndroidToman] > [PriceIosToman]
                            THEN [PriceAndroidToman] ELSE [PriceIosToman] END;
                """);

            migrationBuilder.DropColumn(
                name: "PriceAndroidToman",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.RenameColumn(
                name: "PriceIosToman",
                schema: "dbo",
                table: "Categories",
                newName: "PriceMobileToman");

            foreach (var table in new[] { "CartItems", "OrderItems" })
            {
                migrationBuilder.Sql(
                    $"""
                     UPDATE [dbo].[{table}]
                        SET [IncludeIos] = CASE WHEN [IncludeIos] = 1 OR [IncludeAndroid] = 1
                                                THEN 1 ELSE 0 END;
                     """);

                migrationBuilder.DropColumn(
                    name: "IncludeAndroid",
                    schema: "dbo",
                    table: table);

                migrationBuilder.RenameColumn(
                    name: "IncludeIos",
                    schema: "dbo",
                    table: table,
                    newName: "IncludeMobile");
            }
        }
    }
}
