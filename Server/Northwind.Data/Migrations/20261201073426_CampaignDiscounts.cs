using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class CampaignDiscounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BundleDiscountMode",
                schema: "dbo",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CampaignDiscountToman",
                schema: "dbo",
                table: "Orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "CampaignId",
                schema: "dbo",
                table: "OrderItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CampaignTitle",
                schema: "dbo",
                table: "OrderItems",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiscountPercent",
                schema: "dbo",
                table: "OrderItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountToman",
                schema: "dbo",
                table: "OrderItems",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPriceBeforeDiscountToman",
                schema: "dbo",
                table: "OrderItems",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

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
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DiscountCampaigns",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Occasion = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    PercentOff = table.Column<int>(type: "int", nullable: false),
                    MaxDiscountPerUnitToman = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    StartsAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IncludesBundles = table.Column<bool>(type: "bit", nullable: false),
                    StackWithCodes = table.Column<bool>(type: "bit", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountCampaigns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiscountCampaignTargets",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountCampaignTargets", x => x.Id);
                    table.CheckConstraint("CK_DiscountCampaignTargets_OneTarget", "[ProductId] IS NOT NULL OR [CategoryId] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_DiscountCampaignTargets_DiscountCampaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalSchema: "dbo",
                        principalTable: "DiscountCampaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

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
                name: "IX_DiscountCampaigns_Window",
                schema: "dbo",
                table: "DiscountCampaigns",
                columns: new[] { "IsActive", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCampaignTargets_Category",
                schema: "dbo",
                table: "DiscountCampaignTargets",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCampaignTargets_Product",
                schema: "dbo",
                table: "DiscountCampaignTargets",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "UX_DiscountCampaignTargets_Target",
                schema: "dbo",
                table: "DiscountCampaignTargets",
                columns: new[] { "CampaignId", "ProductId", "CategoryId" },
                unique: true,
                filter: "[ProductId] IS NOT NULL AND [CategoryId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BundleItems",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DiscountCampaignTargets",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DiscountCampaigns",
                schema: "dbo");

            migrationBuilder.DropColumn(
                name: "BundleDiscountMode",
                schema: "dbo",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CampaignDiscountToman",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CampaignId",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "CampaignTitle",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "DiscountPercent",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "DiscountToman",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "UnitPriceBeforeDiscountToman",
                schema: "dbo",
                table: "OrderItems");
        }
    }
}
