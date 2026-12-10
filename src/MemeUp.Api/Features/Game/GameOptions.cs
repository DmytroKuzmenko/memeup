namespace MemeUp.Api.Features.Game;

public sealed class GameOptions
{
    public const string SectionName = "Game";

    /// <summary>Extra time after a Task's limit, absorbing network latency.</summary>
    public TimeSpan TimerGrace { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Minimum wait before a completed Level can be replayed.</summary>
    public TimeSpan ReplayCooldown { get; set; } = TimeSpan.FromSeconds(30);
}
