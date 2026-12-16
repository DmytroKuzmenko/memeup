using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MemeUp.Core.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MemeCriticNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CriticNotes",
                table: "Memes",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CriticNotes",
                table: "Memes");
        }
    }
}
