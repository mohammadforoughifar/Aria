using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class TestimonialMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DurationSeconds",
                schema: "dbo",
                table: "Testimonials",
                type: "int",
                nullable: true);

            // ردیف‌هایِ موجود از قبل رویِ سایت دیده می‌شدند؛ پس پیش‌فرض «منتشرشده» است.
            migrationBuilder.AddColumn<bool>(
                name: "IsPublished",
                schema: "dbo",
                table: "Testimonials",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // ردیف‌هایِ قبلی همه متنی بودند؛ مقدارِ پیش‌فرض باید نامِ معتبرِ
            // همان عضوِ enum باشد وگرنه خواندنِ ردیف‌هایِ قدیمی خطا می‌دهد.
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "dbo",
                table: "Testimonials",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Text");

            migrationBuilder.AddColumn<string>(
                name: "MediaUrl",
                schema: "dbo",
                table: "Testimonials",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PosterUrl",
                schema: "dbo",
                table: "Testimonials",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                schema: "dbo",
                table: "Testimonials",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Testimonials_Published_Order",
                schema: "dbo",
                table: "Testimonials",
                columns: new[] { "IsPublished", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Testimonials_Published_Order",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "DurationSeconds",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "IsPublished",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "MediaUrl",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "PosterUrl",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                schema: "dbo",
                table: "Testimonials");
        }
    }
}
