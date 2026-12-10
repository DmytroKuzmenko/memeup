using MemeUp.AI;
using MemeUp.AI.Budget;
using MemeUp.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class AiUsageStoreTests(ApiFactory api)
{
    [Fact]
    public async Task Spend_is_stored_in_postgres_and_summed_per_feature_and_day()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IAiUsageStore>();
        Assert.IsNotType<InMemoryAiUsageStore>(store);

        // Far-future timestamps keep this test independent of usage written by other tests.
        var day = new DateTimeOffset(2099, 3, 1, 0, 0, 0, TimeSpan.Zero);
        await store.RecordAsync(new AiUsageRecord(day.AddHours(1), AiFeature.Tutor, "m", 10, 2, 0.010m), default);
        await store.RecordAsync(new AiUsageRecord(day.AddHours(2), AiFeature.Tutor, "m", 10, 2, 0.015m), default);
        await store.RecordAsync(new AiUsageRecord(day.AddHours(3), AiFeature.Critic, "m", 10, 2, null), default);
        await store.RecordAsync(new AiUsageRecord(day.AddHours(-1), AiFeature.Tutor, "m", 10, 2, 1m), default);

        Assert.Equal(0.025m, await store.SpentSinceAsync(day, AiFeature.Tutor, default));
        Assert.Equal(0.025m, await store.SpentSinceAsync(day, null, default));
    }
}
