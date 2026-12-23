using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MemeUp.Core.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FreeAnswerGrading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReferenceAnswer",
                table: "Tasks",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rubric",
                table: "Tasks",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GradeCache",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    Score = table.Column<int>(type: "integer", nullable: false),
                    Feedback = table.Column<string>(type: "character varying(800)", maxLength: 800, nullable: false),
                    Correction = table.Column<string>(type: "character varying(1100)", maxLength: 1100, nullable: true),
                    PromptVersion = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Hits = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeCache", x => x.Key);
                    table.ForeignKey(
                        name: "FK_GradeCache_Tasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GradeCache_TaskId",
                table: "GradeCache",
                column: "TaskId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GradeCache");

            migrationBuilder.DropColumn(
                name: "ReferenceAnswer",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "Rubric",
                table: "Tasks");
        }
    }
}
