using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MemeUp.Core.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AiUsagePromptVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PromptVersion",
                table: "AiUsage",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PromptVersion",
                table: "AiUsage");
        }
    }
}
