using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemovePlansAndBundleItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CartItems_Plans_PlanId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Licenses_Plans_PlanId",
                schema: "dbo",
                table: "Licenses");

            migrationBuilder.DropIndex(
                name: "UX_CartItems_Session_Plan_User_Cloud",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_PlanId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropIndex(
                name: "IX_Licenses_PlanId",
                schema: "dbo",
                table: "Licenses");

            migrationBuilder.AddColumn<Guid>(
                name: "ProductId",
                schema: "dbo",
                table: "CartItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Existing cart rows keep their product through the plan they pointed at.
            migrationBuilder.Sql(
                "UPDATE c SET c.ProductId = p.ProductId FROM dbo.CartItems AS c INNER JOIN dbo.Plans AS p ON p.Id = c.PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_ProductId",
                schema: "dbo",
                table: "CartItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "UX_CartItems_Session_Product_User_Cloud",
                schema: "dbo",
                table: "CartItems",
                columns: new[] { "SessionKey", "ProductId", "UserId", "CloudMonths" },
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_CartItems_Products_ProductId",
                schema: "dbo",
                table: "CartItems",
                column: "ProductId",
                principalSchema: "dbo",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropColumn(
                name: "PlanId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropColumn(
                name: "PlanId",
                schema: "dbo",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "PlanId",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "PlanName",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "BundleDiscountMode",
                schema: "dbo",
                table: "Products");

            migrationBuilder.DropTable(
                name: "BundleItems",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Plans",
                schema: "dbo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Plans",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    BillingType = table.Column<int>(type: "int", nullable: false),
                    PriceToman = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Seats = table.Column<int>(type: "int", nullable: false),
                    LicenseMonths = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    Features = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsPopular = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Plans_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BundleItems",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BundleProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModuleProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BundleItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BundleItems_Products_BundleProductId",
                        column: x => x.BundleProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BundleItems_Products_ModuleProductId",
                        column: x => x.ModuleProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.NoAction);
                });

            migrationBuilder.AddColumn<int>(
                name: "BundleDiscountMode",
                schema: "dbo",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PlanName",
                schema: "dbo",
                table: "OrderItems",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "PlanId",
                schema: "dbo",
                table: "OrderItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "PlanId",
                schema: "dbo",
                table: "Licenses",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PlanId",
                schema: "dbo",
                table: "CartItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Plans_Product_Sort",
                schema: "dbo",
                table: "Plans",
                columns: new[] { "ProductId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_BundleItems_ModuleProductId",
                schema: "dbo",
                table: "BundleItems",
                column: "ModuleProductId");

            migrationBuilder.CreateIndex(
                name: "UX_BundleItems_Bundle_Module",
                schema: "dbo",
                table: "BundleItems",
                columns: new[] { "BundleProductId", "ModuleProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_PlanId",
                schema: "dbo",
                table: "CartItems",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "UX_CartItems_Session_Plan_User_Cloud",
                schema: "dbo",
                table: "CartItems",
                columns: new[] { "SessionKey", "PlanId", "UserId", "CloudMonths" },
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Licenses_PlanId",
                schema: "dbo",
                table: "Licenses",
                column: "PlanId");

            migrationBuilder.DropIndex(
                name: "UX_CartItems_Session_Product_User_Cloud",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_ProductId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropForeignKey(
                name: "FK_CartItems_Products_ProductId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropColumn(
                name: "ProductId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.AddForeignKey(
                name: "FK_CartItems_Plans_PlanId",
                schema: "dbo",
                table: "CartItems",
                column: "PlanId",
                principalSchema: "dbo",
                principalTable: "Plans",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Licenses_Plans_PlanId",
                schema: "dbo",
                table: "Licenses",
                column: "PlanId",
                principalSchema: "dbo",
                principalTable: "Plans",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
