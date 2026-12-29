using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class ZarinpalCheckoutPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Authority",
                schema: "dbo",
                table: "Payments",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OrderId",
                schema: "dbo",
                table: "PackageCartSelections",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Payments_Authority",
                schema: "dbo",
                table: "Payments",
                column: "Authority",
                unique: true,
                filter: "[Authority] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PackageCartSelections_OrderId",
                schema: "dbo",
                table: "PackageCartSelections",
                column: "OrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_PackageCartSelections_Orders_OrderId",
                schema: "dbo",
                table: "PackageCartSelections",
                column: "OrderId",
                principalSchema: "dbo",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PackageCartSelections_Orders_OrderId",
                schema: "dbo",
                table: "PackageCartSelections");

            migrationBuilder.DropIndex(
                name: "UX_Payments_Authority",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_PackageCartSelections_OrderId",
                schema: "dbo",
                table: "PackageCartSelections");

            migrationBuilder.DropColumn(
                name: "Authority",
                schema: "dbo",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "OrderId",
                schema: "dbo",
                table: "PackageCartSelections");
        }
    }
}
