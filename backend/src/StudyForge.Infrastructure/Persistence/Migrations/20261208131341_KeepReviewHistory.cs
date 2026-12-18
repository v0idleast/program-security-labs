using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KeepReviewHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DeckId",
                table: "ReviewLogs",
                type: "TEXT",
                nullable: true);

            // Reviews made before this migration get the deck of their card.
            migrationBuilder.Sql("UPDATE \"ReviewLogs\" SET \"DeckId\" = (SELECT \"DeckId\" FROM \"Cards\" WHERE \"Cards\".\"Id\" = \"ReviewLogs\".\"CardId\");");

            migrationBuilder.DropForeignKey(
                name: "FK_ReviewLogs_Cards_CardId",
                table: "ReviewLogs");

            migrationBuilder.AlterColumn<Guid>(
                name: "CardId",
                table: "ReviewLogs",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "TEXT");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewLogs_DeckId",
                table: "ReviewLogs",
                column: "DeckId");

            migrationBuilder.AddForeignKey(
                name: "FK_ReviewLogs_Cards_CardId",
                table: "ReviewLogs",
                column: "CardId",
                principalTable: "Cards",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ReviewLogs_Decks_DeckId",
                table: "ReviewLogs",
                column: "DeckId",
                principalTable: "Decks",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old schema cannot hold reviews of deleted cards.
            migrationBuilder.Sql("DELETE FROM \"ReviewLogs\" WHERE \"CardId\" IS NULL;");

            migrationBuilder.DropForeignKey(
                name: "FK_ReviewLogs_Cards_CardId",
                table: "ReviewLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ReviewLogs_Decks_DeckId",
                table: "ReviewLogs");

            migrationBuilder.DropIndex(
                name: "IX_ReviewLogs_DeckId",
                table: "ReviewLogs");

            migrationBuilder.DropColumn(
                name: "DeckId",
                table: "ReviewLogs");

            migrationBuilder.AlterColumn<Guid>(
                name: "CardId",
                table: "ReviewLogs",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ReviewLogs_Cards_CardId",
                table: "ReviewLogs",
                column: "CardId",
                principalTable: "Cards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
