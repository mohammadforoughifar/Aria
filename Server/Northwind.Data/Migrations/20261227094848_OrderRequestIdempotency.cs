using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class OrderRequestIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RequestId",
                schema: "dbo",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestPayloadHash",
                schema: "dbo",
                table: "Orders",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestScopeHash",
                schema: "dbo",
                table: "Orders",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Orders_RequestId",
                schema: "dbo",
                table: "Orders",
                column: "RequestId",
                unique: true,
                filter: "[RequestId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Orders_RequestId",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RequestId",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RequestPayloadHash",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RequestScopeHash",
                schema: "dbo",
                table: "Orders");
        }
    }
}
