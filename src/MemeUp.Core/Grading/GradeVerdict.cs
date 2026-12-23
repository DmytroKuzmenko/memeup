using System.ComponentModel;
using MemeUp.AI.Structured;

namespace MemeUp.Core.Grading;

/// <summary>Structured output of the answer-grading prompt.</summary>
public sealed record GradeVerdict(
    [property: Description("0 to 100: how well the answer meets the rubric. 60 or more means the task is passed.")] int Score,
    [property: Description("Two or three encouraging sentences to the learner, in the requested feedback language: what worked, and the one most useful thing to improve.")]
    string Feedback,
    [property: Description("The learner's own answer with its German mistakes corrected, keeping their idea. Null when there was nothing to correct or the answer was not an attempt.")]
    string? Correction) : ISelfValidating
{
    public const int MaxFeedbackLength = 700;

    public IEnumerable<string> Validate()
    {
        if (Score is < 0 or > 100)
        {
            yield return "score must be between 0 and 100.";
        }

        if (string.IsNullOrWhiteSpace(Feedback))
        {
            yield return "feedback is required.";
        }
        else if (Feedback.Length > MaxFeedbackLength)
        {
            yield return $"feedback must be at most {MaxFeedbackLength} characters.";
        }

        if (Correction is { Length: > AnswerGrader.MaxAnswerLength * 2 })
        {
            yield return "correction is far longer than the answer; correct the learner's text, do not rewrite it.";
        }
    }
}
