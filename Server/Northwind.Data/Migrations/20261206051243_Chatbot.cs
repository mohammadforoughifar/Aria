using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class Chatbot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChatbotApiKey",
                schema: "dbo",
                table: "SiteSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChatbotBaseUrl",
                schema: "dbo",
                table: "SiteSettings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ChatbotEnabled",
                schema: "dbo",
                table: "SiteSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "ChatbotModel",
                schema: "dbo",
                table: "SiteSettings",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "gpt-4o-mini");

            migrationBuilder.AddColumn<string>(
                name: "ChatbotWelcome",
                schema: "dbo",
                table: "SiteSettings",
                type: "nvarchar(600)",
                maxLength: 600,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ChatConversations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GuestName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    PageUrl = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    UserMessageCount = table.Column<int>(type: "int", nullable: false),
                    UnansweredCount = table.Column<int>(type: "int", nullable: false),
                    LastActivityAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatConversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatConversations_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessages",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    LinkUrl = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatMessages_ChatConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalSchema: "dbo",
                        principalTable: "ChatConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversations_Activity",
                schema: "dbo",
                table: "ChatConversations",
                column: "LastActivityAt");

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversations_Session",
                schema: "dbo",
                table: "ChatConversations",
                column: "SessionKey");

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversations_UserId",
                schema: "dbo",
                table: "ChatConversations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_Conversation_Date",
                schema: "dbo",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChatMessages",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ChatConversations",
                schema: "dbo");

            migrationBuilder.DropColumn(
                name: "ChatbotApiKey",
                schema: "dbo",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "ChatbotBaseUrl",
                schema: "dbo",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "ChatbotEnabled",
                schema: "dbo",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "ChatbotModel",
                schema: "dbo",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "ChatbotWelcome",
                schema: "dbo",
                table: "SiteSettings");
        }
    }
}
