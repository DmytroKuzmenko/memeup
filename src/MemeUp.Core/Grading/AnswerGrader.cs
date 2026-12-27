using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MemeUp.AI;
using MemeUp.AI.Prompts;
using MemeUp.AI.Safety;
using MemeUp.AI.Structured;
using MemeUp.Core.Content;
using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Core.Grading;

public enum GradeSource
{
    /// <summary>Graded by the model just now.</summary>
    Model,

    /// <summary>The same answer to the same Task was graded before (exact match).</summary>
    Cache,

    /// <summary>Decided without a model: the answer was an attempt to instruct the grader.</summary>
    Guard,
}

public sealed record AnswerGrade(int Score, string Feedback, string? Correction, GradeSource Source)
{
    public bool Passed => Score >= AnswerGrader.PassScore;
}

/// <summary>
/// Grades Free-Answer Tasks against their rubric on a cheap model (#26). Order: a guard against answers that try to
/// instruct the grader (no model call), then the exact-match cache, then the model. Callers check rate limits between
/// <see cref="FindCachedAsync"/> and <see cref="GradeAsync"/>, so cache hits stay free.
/// </summary>
public sealed class AnswerGrader(
    [FromKeyedServices(AiFeature.AnswerGrading)] IChatClient grader,
    IPromptLibrary prompts,
    MemeUpDbContext db,
    TimeProvider clock)
{
    public const int MaxAnswerLength = 500;
    public const int PassScore = 60;
    private const string PromptId = "answer-grading";

    /// <summary>Whitespace-normalised NFC text. Case is kept: "Bahn" and "bahn" can deserve different grades.</summary>
    public static string Normalize(string? answer) =>
        string.Join(' ', (answer ?? string.Empty).Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>An answer that reads like instructions to the grader scores 0, without a model call.</summary>
    public static AnswerGrade? Guard(string answer, ExplanationLanguage language) =>
        UntrustedText.LooksLikeInjection(answer)
            ? new AnswerGrade(0, GuardFeedback(language), null, GradeSource.Guard)
            : null;

    public async Task<AnswerGrade?> FindCachedAsync(TaskItem task, string answer, ExplanationLanguage language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(task);
        var key = CacheKey(task, answer, language, Template().PromptVersion);
        var expiredAt = clock.GetUtcNow() - GradeCacheEntry.Lifetime;
        var entry = await db.GradeCache.AsNoTracking().FirstOrDefaultAsync(e => e.Key == key && e.CreatedAt > expiredAt, ct);
        if (entry is null)
        {
            return null;
        }

        // Set-based, so the caller's tracked entities (the open attempt) are not touched.
        await db.GradeCache.Where(e => e.Key == key).ExecuteUpdateAsync(s => s.SetProperty(e => e.Hits, e => e.Hits + 1), ct);
        Activity.Current?.SetTag("memeup.grading.cache", "hit");
        return new AnswerGrade(entry.Score, entry.Feedback, entry.Correction, GradeSource.Cache);
    }

    /// <summary>Asks the model and caches the verdict. Throws <see cref="AI.Routing.AiFeatureUnavailableException"/> when AI is off or over budget.</summary>
    public async Task<AnswerGrade> GradeAsync(TaskItem task, string answer, ExplanationLanguage language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(task);
        var template = Template();
        var prompt = template.Render(new Dictionary<string, string>
        {
            ["task_type"] = task.Type == TaskType.CaptionIt ? "Caption It: write a German caption for the meme" : "Explain the Joke: explain in German why the meme is funny",
            ["task_prompt"] = UntrustedText.Fence(task.HeaderText, 1000),
            ["rubric"] = UntrustedText.Fence(task.Rubric, TaskValidatorLimits.Rubric),
            ["reference_answer"] = UntrustedText.Fence(task.ReferenceAnswer, TaskValidatorLimits.Reference),
            ["meme"] = UntrustedText.Fence(await MemeContextAsync(task, ct), 4000),
            ["answer"] = UntrustedText.Fence(answer, MaxAnswerLength),
            ["feedback_language"] = FeedbackLanguage(language),
        });

        Activity.Current?.SetTag("memeup.grading.cache", "miss");
        var verdict = (await grader.GetObjectAsync<GradeVerdict>(prompt,
            extraChecks: v => LanguageChecks.Problems(v.Feedback, language).Select(p => $"feedback {p}"),
            cancellationToken: ct)).Value;

        var (feedback, correction) = (verdict.Feedback.Trim(), string.IsNullOrWhiteSpace(verdict.Correction) ? null : verdict.Correction.Trim());
        var key = CacheKey(task, answer, language, template.PromptVersion);
        var now = clock.GetUtcNow();
        var expiredAt = now - GradeCacheEntry.Lifetime;

        // Two Learners may send the same answer at once: the first write wins, the grade is the same either way.
        // Only an expired row that the cleanup has not reached yet is replaced.
        // Plain SQL rather than Add + SaveChanges, so the caller's unit of work (the open attempt) stays its own.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "GradeCache" ("Key", "TaskId", "Score", "Feedback", "Correction", "PromptVersion", "CreatedAt", "Hits")
            VALUES ({key}, {task.Id}, {verdict.Score}, {feedback}, {correction}, {template.PromptVersion}, {now}, 0)
            ON CONFLICT ("Key") DO UPDATE
            SET "Score" = EXCLUDED."Score", "Feedback" = EXCLUDED."Feedback", "Correction" = EXCLUDED."Correction",
                "CreatedAt" = EXCLUDED."CreatedAt", "Hits" = 0
            WHERE "GradeCache"."CreatedAt" <= {expiredAt}
            """, ct);

        return new AnswerGrade(verdict.Score, feedback, correction, GradeSource.Model);
    }

    public static string CacheKey(TaskItem task, string answer, ExplanationLanguage language, string promptVersion)
    {
        ArgumentNullException.ThrowIfNull(task);
        var material = string.Join('\u001F', task.Id, task.Rubric, task.ReferenceAnswer, promptVersion, language, Normalize(answer));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(material)));
    }

    private PromptTemplate Template() => prompts.Find(PromptId);

    private async Task<string> MemeContextAsync(TaskItem task, CancellationToken ct)
    {
        if (task.MemeId is not { } memeId)
        {
            return "No meme card; rely on the task prompt and the rubric.";
        }

        var meme = await db.Memes.AsNoTracking().Where(m => m.Id == memeId)
            .Select(m => new { m.Transcript, m.Scene, m.Card }).FirstOrDefaultAsync(ct);
        return meme is null
            ? "No meme card; rely on the task prompt and the rubric."
            : JsonSerializer.Serialize(new
            {
                meme.Transcript,
                meme.Scene,
                Meaning = meme.Card?.En.Translation,
                Joke = meme.Card?.En.Humour,
                meme.Card?.En.Kulturnotiz,
            }, StructuredOutput.JsonOptions);
    }

    private static string FeedbackLanguage(ExplanationLanguage language) => language switch
    {
        ExplanationLanguage.Uk => "Ukrainian (never Russian)",
        ExplanationLanguage.De => "simple German, CEFR B1",
        _ => "English",
    };

    private static string GuardFeedback(ExplanationLanguage language) => language switch
    {
        ExplanationLanguage.Uk => "Схоже на інструкції для перевірки, а не на відповідь. Напиши свою відповідь німецькою.",
        ExplanationLanguage.De => "Das sieht nach Anweisungen an die Bewertung aus, nicht nach einer Antwort. Schreib deine Antwort auf Deutsch.",
        _ => "That looks like instructions to the grader, not an answer. Write your answer in German.",
    };

    private static class TaskValidatorLimits
    {
        public const int Rubric = Rules.TaskValidator.MaxRubricLength;
        public const int Reference = Rules.TaskValidator.MaxReferenceAnswerLength;
    }
}
