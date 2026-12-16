using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MemeUp.Core.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MemeReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MemeId",
                table: "Tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LevelId",
                table: "Memes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                table: "Memes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "Memes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedBy",
                table: "Memes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MemeEdits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MemeId = table.Column<Guid>(type: "uuid", nullable: false),
                    CuratorId = table.Column<Guid>(type: "uuid", nullable: false),
                    EditedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    BeforeJson = table.Column<string>(type: "jsonb", nullable: false),
                    AfterJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemeEdits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemeEdits_Memes_MemeId",
                        column: x => x.MemeId,
                        principalTable: "Memes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_MemeId",
                table: "Tasks",
                column: "MemeId");

            migrationBuilder.CreateIndex(
                name: "IX_Memes_LevelId",
                table: "Memes",
                column: "LevelId");

            migrationBuilder.CreateIndex(
                name: "IX_MemeEdits_EditedAt",
                table: "MemeEdits",
                column: "EditedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MemeEdits_MemeId",
                table: "MemeEdits",
                column: "MemeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Memes_Levels_LevelId",
                table: "Memes",
                column: "LevelId",
                principalTable: "Levels",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Memes_MemeId",
                table: "Tasks",
                column: "MemeId",
                principalTable: "Memes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Memes_Levels_LevelId",
                table: "Memes");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Memes_MemeId",
                table: "Tasks");

            migrationBuilder.DropTable(
                name: "MemeEdits");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_MemeId",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_Memes_LevelId",
                table: "Memes");

            migrationBuilder.DropColumn(
                name: "MemeId",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "LevelId",
                table: "Memes");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                table: "Memes");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "Memes");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                table: "Memes");
        }
    }
}
