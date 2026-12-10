namespace MemeUp.Core.Content;

/// <summary>Choice Task types: checked without AI against a fixed correct answer.</summary>
public enum TaskType
{
    Anagram = 0,
    ImageChoice = 1,
    TextChoice = 2,
    GapFill = 3,
    Matching = 4,
}

public static class TaskTypeExtensions
{
    /// <summary>Whether the Learner answers by typing text per option rather than selecting options.</summary>
    public static bool RequiresTextAnswer(this TaskType type) =>
        type is TaskType.Anagram or TaskType.GapFill or TaskType.Matching;
}
