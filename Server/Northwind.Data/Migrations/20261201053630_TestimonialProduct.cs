using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class TestimonialProduct : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ProductId",
                schema: "dbo",
                table: "Testimonials",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Testimonials_Product_Published",
                schema: "dbo",
                table: "Testimonials",
                columns: new[] { "ProductId", "IsPublished" });

            migrationBuilder.AddForeignKey(
                name: "FK_Testimonials_Products_ProductId",
                schema: "dbo",
                table: "Testimonials",
                column: "ProductId",
                principalSchema: "dbo",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Testimonials_Products_ProductId",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropIndex(
                name: "IX_Testimonials_Product_Published",
                schema: "dbo",
                table: "Testimonials");

            migrationBuilder.DropColumn(
                name: "ProductId",
                schema: "dbo",
                table: "Testimonials");
        }
    }
}
