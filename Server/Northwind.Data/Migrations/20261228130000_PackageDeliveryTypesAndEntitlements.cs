using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class PackageDeliveryTypesAndEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PackageCartSelections_SessionKey_CategoryId",
                schema: "dbo",
                table: "PackageCartSelections");

            migrationBuilder.AddColumn<int>(
                name: "DeliveryType",
                schema: "dbo",
                table: "PackageCartSelections",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CloudAndroidPriceToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CloudDefaultPlatform",
                schema: "dbo",
                table: "Categories",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CloudIosPriceToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CloudWebPriceToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LocalDefaultPlatform",
                schema: "dbo",
                table: "Categories",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CloudBasePriceToman",
                schema: "dbo",
                table: "Products",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "UserPackageEntitlements",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryType = table.Column<int>(type: "int", nullable: false),
                    Platforms = table.Column<int>(type: "int", nullable: false),
                    Users = table.Column<int>(type: "int", nullable: false),
                    Companies = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPackageEntitlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPackageEntitlements_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "dbo",
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPackageEntitlements_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserPackageEntitlementProducts",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntitlementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPackageEntitlementProducts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPackageEntitlementProducts_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPackageEntitlementProducts_UserPackageEntitlements_EntitlementId",
                        column: x => x.EntitlementId,
                        principalSchema: "dbo",
                        principalTable: "UserPackageEntitlements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PackageCartSelections_SessionKey_CategoryId_DeliveryType",
                schema: "dbo",
                table: "PackageCartSelections",
                columns: new[] { "SessionKey", "CategoryId", "DeliveryType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPackageEntitlements_CategoryId",
                schema: "dbo",
                table: "UserPackageEntitlements",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPackageEntitlements_UserId_CategoryId_DeliveryType",
                schema: "dbo",
                table: "UserPackageEntitlements",
                columns: new[] { "UserId", "CategoryId", "DeliveryType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPackageEntitlementProducts_EntitlementId_ProductId",
                schema: "dbo",
                table: "UserPackageEntitlementProducts",
                columns: new[] { "EntitlementId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPackageEntitlementProducts_ProductId",
                schema: "dbo",
                table: "UserPackageEntitlementProducts",
                column: "ProductId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserPackageEntitlementProducts",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "UserPackageEntitlements",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_PackageCartSelections_SessionKey_CategoryId_DeliveryType",
                schema: "dbo",
                table: "PackageCartSelections");

            migrationBuilder.DropColumn(
                name: "DeliveryType",
                schema: "dbo",
                table: "PackageCartSelections");

            migrationBuilder.DropColumn(
                name: "CloudAndroidPriceToman",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "CloudDefaultPlatform",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "CloudIosPriceToman",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "CloudWebPriceToman",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "LocalDefaultPlatform",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "CloudBasePriceToman",
                schema: "dbo",
                table: "Products");

            migrationBuilder.CreateIndex(
                name: "IX_PackageCartSelections_SessionKey_CategoryId",
                schema: "dbo",
                table: "PackageCartSelections",
                columns: new[] { "SessionKey", "CategoryId" },
                unique: true);
        }
    }
}
