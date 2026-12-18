using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KeepQuizResultsAndMarkImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quizzes_Decks_DeckId",
                table: "Quizzes");

            migrationBuilder.AlterColumn<Guid>(
                name: "DeckId",
                table: "Quizzes",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "TEXT");

            migrationBuilder.AddColumn<bool>(
                name: "IsImported",
                table: "Cards",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddForeignKey(
                name: "FK_Quizzes_Decks_DeckId",
                table: "Quizzes",
                column: "DeckId",
                principalTable: "Decks",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old schema cannot hold results of deleted decks.
            migrationBuilder.Sql("DELETE FROM \"Quizzes\" WHERE \"DeckId\" IS NULL;");

            migrationBuilder.DropForeignKey(
                name: "FK_Quizzes_Decks_DeckId",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "IsImported",
                table: "Cards");

            migrationBuilder.AlterColumn<Guid>(
                name: "DeckId",
                table: "Quizzes",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Quizzes_Decks_DeckId",
                table: "Quizzes",
                column: "DeckId",
                principalTable: "Decks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
