using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MemeUp.Core.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MemeOriginalImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OriginalImageUrl",
                table: "Memes",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OriginalImageUrl",
                table: "Memes");
        }
    }
}
