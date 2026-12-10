using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MemeUp.Core.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContentIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Themes",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Tasks",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Levels",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_TaskProgress_TaskId",
                table: "TaskProgress",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskAttempts_TaskId",
                table: "TaskAttempts",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_LevelProgress_LevelId",
                table: "LevelProgress",
                column: "LevelId");

            migrationBuilder.AddForeignKey(
                name: "FK_LevelProgress_Levels_LevelId",
                table: "LevelProgress",
                column: "LevelId",
                principalTable: "Levels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskAttempts_Tasks_TaskId",
                table: "TaskAttempts",
                column: "TaskId",
                principalTable: "Tasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskProgress_Tasks_TaskId",
                table: "TaskProgress",
                column: "TaskId",
                principalTable: "Tasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LevelProgress_Levels_LevelId",
                table: "LevelProgress");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskAttempts_Tasks_TaskId",
                table: "TaskAttempts");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskProgress_Tasks_TaskId",
                table: "TaskProgress");

            migrationBuilder.DropIndex(
                name: "IX_TaskProgress_TaskId",
                table: "TaskProgress");

            migrationBuilder.DropIndex(
                name: "IX_TaskAttempts_TaskId",
                table: "TaskAttempts");

            migrationBuilder.DropIndex(
                name: "IX_LevelProgress_LevelId",
                table: "LevelProgress");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Themes");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Levels");
        }
    }
}
