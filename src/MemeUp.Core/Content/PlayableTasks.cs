using System.Linq.Expressions;
using MemeUp.Core.Memes;

namespace MemeUp.Core.Content;

/// <summary>Which Tasks learners can see: published, and not about a Meme that is hidden by a Takedown Request.</summary>
public static class PlayableTasks
{
    public static Expression<Func<TaskItem, bool>> Filter(IQueryable<Meme> memes) =>
        t => t.Status == PublishStatus.Published
            && (t.MemeId == null || !memes.Any(m => m.Id == t.MemeId && m.HiddenAt != null));
}
