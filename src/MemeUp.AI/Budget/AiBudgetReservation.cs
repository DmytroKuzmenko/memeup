namespace MemeUp.AI.Budget;

/// <summary>Budget held for one call in flight. Disposing returns it, after the call has been charged.</summary>
public sealed class AiBudgetReservation : IAsyncDisposable
{
    private readonly AiBudgetGate _gate;
    private readonly AiFeature _feature;

    internal AiBudgetReservation(AiBudgetGate gate, AiFeature feature, decimal amount) =>
        (_gate, _feature, Amount) = (gate, feature, amount);

    /// <summary>The upper cost estimate of the call, charged when its real cost is unknown.</summary>
    public decimal Amount { get; }

    public ValueTask DisposeAsync() => _gate.ReleaseAsync(_feature, Amount);
}
