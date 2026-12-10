using MemeUp.Core.Progress;
using MemeUp.Core.Rules;

namespace MemeUp.Core.Tests;

public sealed class LevelLockingTests
{
    [Fact]
    public void Locks_every_level_after_the_first_open_one()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var statuses = LevelLocking.Compute([
            new(a, 0, LevelStatus.InProgress),
            new(b, 1, LevelStatus.NotStarted),
            new(c, 2, LevelStatus.NotStarted),
        ]);

        Assert.Equal(LevelStatus.InProgress, statuses[a]);
        Assert.Equal(LevelStatus.Locked, statuses[b]);
        Assert.Equal(LevelStatus.Locked, statuses[c]);
    }

    [Fact]
    public void Completed_levels_stay_completed()
    {
        var ids = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();

        var statuses = LevelLocking.Compute(ids.Select((id, i) => new LevelLockInput(id, i, LevelStatus.Completed)));

        Assert.All(statuses.Values, s => Assert.Equal(LevelStatus.Completed, s));
    }

    [Fact]
    public void Level_after_completed_one_is_open()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var statuses = LevelLocking.Compute([
            new(a, 0, LevelStatus.Completed),
            new(b, 1, LevelStatus.NotStarted),
            new(c, 2, LevelStatus.NotStarted),
        ]);

        Assert.Equal(LevelStatus.Completed, statuses[a]);
        Assert.Equal(LevelStatus.NotStarted, statuses[b]);
        Assert.Equal(LevelStatus.Locked, statuses[c]);
    }

    [Fact]
    public void Orders_by_order_index_regardless_of_input_order_or_gaps()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var statuses = LevelLocking.Compute([
            new(c, 10, LevelStatus.NotStarted),
            new(b, 5, LevelStatus.InProgress),
            new(a, 0, LevelStatus.Completed),
        ]);

        Assert.Equal(LevelStatus.Completed, statuses[a]);
        Assert.Equal(LevelStatus.InProgress, statuses[b]);
        Assert.Equal(LevelStatus.Locked, statuses[c]);
    }

    [Fact]
    public void A_stored_locked_status_is_ignored_for_the_open_level()
    {
        var a = Guid.NewGuid();

        var statuses = LevelLocking.Compute([new(a, 0, LevelStatus.Locked)]);

        Assert.Equal(LevelStatus.NotStarted, statuses[a]);
    }
}
