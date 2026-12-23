namespace MemeUp.Core.Content;

/// <summary>
/// Choice Task types are checked without AI against a fixed correct answer; Free-Answer Task types
/// (<see cref="CaptionIt"/>, <see cref="ExplainJoke"/>) are graded by AI against a rubric.
/// </summary>
public enum TaskType
{
    Anagram = 0,
    ImageChoice = 1,
    TextChoice = 2,
    GapFill = 3,
    Matching = 4,

    /// <summary>Free answer: write a German caption for the Meme.</summary>
    CaptionIt = 5,

    /// <summary>Free answer: explain in German why the Meme is funny.</summary>
    ExplainJoke = 6,
}

public static class TaskTypeExtensions
{
    /// <summary>Whether the Learner answers by typing text per option rather than selecting options.</summary>
    public static bool RequiresTextAnswer(this TaskType type) =>
        type is TaskType.Anagram or TaskType.GapFill or TaskType.Matching;

    /// <summary>Whether the Learner writes their own answer, graded by AI (a Free-Answer Task).</summary>
    public static bool IsFreeAnswer(this TaskType type) => type is TaskType.CaptionIt or TaskType.ExplainJoke;
}
