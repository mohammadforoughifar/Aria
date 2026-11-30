using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class TestimonialReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "dbo",
                table: "Testimonials",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                // ردیف‌هایِ موجود از قبل منتشر شده‌اند؛ پس «تأییدشده» می‌شوند.
                defaultValue: "Approved");

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "dbo",
                table: "Testimonials",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Testimonials_Status_Date",
                schema: "dbo",
                table: "Testimonials",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Testimonials_UserId",
                schema: "dbo",
                table: "Testimonials",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Testimonials_Users_UserId",
                schema: "dbo",
                table: "Testimonials",
                column: "UserId",
                principalSchema: "dbo",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Testimonials_Users_UserId",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropIndex(
                name: "IX_Testimonials_Status_Date",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropIndex(
                name: "IX_Testimonials_UserId",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "dbo",
                table: "Testimonials");
        }
    }
}
