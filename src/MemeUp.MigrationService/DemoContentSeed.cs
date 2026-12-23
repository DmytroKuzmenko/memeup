using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.MigrationService;

/// <summary>
/// Small, text-only demo content so the game is playable before real Memes exist.
/// Runs in Development, and in production only while Seed:DemoContent is true. Idempotent: skips if any Theme exists.
/// </summary>
internal static class DemoContentSeed
{
    public static async Task<bool> SeedAsync(MemeUpDbContext db, CancellationToken ct)
    {
        if (await db.Themes.AnyAsync(ct).ConfigureAwait(false))
        {
            return false;
        }

        var bahn = PublishedTheme("Deutsche Bahn", 0,
            PublishedLevel("Verspätung", 0,
                Explained(
                    Choice("Was bedeutet „Verspätung“?", ("delay", true), ("platform", false), ("ticket inspection", false)),
                    new LocalizedText(
                        "„Verspätung“ is the delay of a train. Deutsche Bahn delays are a national running joke.",
                        "„Verspätung“ — це запізнення потяга. Запізнення Deutsche Bahn — улюблений жарт німців.",
                        "„Verspätung“ heißt: Der Zug kommt zu spät. Über die Bahn lachen alle Deutschen.")),
                GapFill("Der ICE hat heute wieder 40 Minuten ___.", "Verspätung"),
                Anagram("Wo hält der Zug? Ordne die Buchstaben: S L E G I", "Gleis")),
            PublishedLevel("Schienenersatzverkehr", 1,
                Choice("Was ist „Schienenersatzverkehr“?", ("a bus replacing the train", true), ("a faster train", false)),
                Matching(("Zug", "train"), ("Gleis", "platform"), ("Fahrkarte", "ticket"))));

        var buerokratie = PublishedTheme("Bürokratie", 1,
            PublishedLevel("Termin beim Bürgeramt", 0,
                Choice("Was braucht man fast immer beim Bürgeramt?", ("einen Termin", true), ("gute Laune", false), ("ein Fahrrad", false)),
                GapFill("Ohne ___ geht in Deutschland gar nichts.", "Formular")));

        db.Themes.AddRange(bahn, buerokratie);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return true;
    }

    private static Theme PublishedTheme(string name, int order, params Level[] levels)
    {
        var theme = new Theme { Name = name, OrderIndex = order, Status = PublishStatus.Published };
        theme.Levels.AddRange(levels);
        return theme;
    }

    private static Level PublishedLevel(string name, int order, params TaskItem[] tasks)
    {
        var level = new Level { Name = name, OrderIndex = order, TimeLimitSec = 60, Status = PublishStatus.Published };
        for (var i = 0; i < tasks.Length; i++)
        {
            tasks[i].OrderIndex = i;
            level.Tasks.Add(tasks[i]);
        }

        return level;
    }

    private static TaskItem NewTask(TaskType type, string header) => new()
    {
        Type = type,
        HeaderText = header,
        PointsAttempt1 = 10,
        PointsAttempt2 = 5,
        PointsAttempt3 = 2,
        Status = PublishStatus.Published,
    };

    private static TaskItem Explained(TaskItem task, LocalizedText explanation)
    {
        task.ExplanationText = explanation.En;
        task.ExplanationTranslations = new Dictionary<string, string>(explanation.ToDictionary());
        return task;
    }

    private static TaskItem Choice(string header, params (string Label, bool IsCorrect)[] options)
    {
        var task = NewTask(TaskType.TextChoice, header);
        task.Options.AddRange(options.Select(o => new TaskOption { Label = o.Label, IsCorrect = o.IsCorrect }));
        return task;
    }

    private static TaskItem GapFill(string header, string answer)
    {
        var task = NewTask(TaskType.GapFill, header);
        task.Options.Add(new TaskOption { Label = "___", CorrectAnswer = answer });
        return task;
    }

    private static TaskItem Anagram(string header, string answer)
    {
        var task = NewTask(TaskType.Anagram, header);
        task.Options.Add(new TaskOption { Label = header[(header.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim(), CorrectAnswer = answer });
        return task;
    }

    private static TaskItem Matching(params (string Label, string Answer)[] pairs)
    {
        var task = NewTask(TaskType.Matching, "Was passt zusammen?");
        task.Options.AddRange(pairs.Select(p => new TaskOption { Label = p.Label, CorrectAnswer = p.Answer }));
        return task;
    }
}
