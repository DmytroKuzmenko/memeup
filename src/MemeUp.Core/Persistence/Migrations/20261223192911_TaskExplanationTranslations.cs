using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MemeUp.Core.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskExplanationTranslations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExplanationTranslations",
                table: "Tasks",
                type: "jsonb",
                nullable: true);

            // Draft Tasks generated before #29 hold their explanation as one English string. Keep it as the
            // English text; uk and de stay empty, so approval asks the Curator to fill them in.
            migrationBuilder.Sql("""
                UPDATE "Memes" m
                SET "DraftTasks" = (
                    SELECT jsonb_agg(
                        CASE WHEN jsonb_typeof(t -> 'explanation') = 'string'
                             THEN jsonb_set(t, '{explanation}', jsonb_build_object('en', t -> 'explanation', 'uk', '', 'de', ''))
                             ELSE t END
                        ORDER BY i)
                    FROM jsonb_array_elements(m."DraftTasks") WITH ORDINALITY AS d(t, i))
                WHERE jsonb_typeof(m."DraftTasks") = 'array'
                  AND EXISTS (SELECT 1 FROM jsonb_array_elements(m."DraftTasks") t WHERE jsonb_typeof(t -> 'explanation') = 'string');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExplanationTranslations",
                table: "Tasks");
        }
    }
}
