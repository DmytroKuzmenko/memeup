using System.Net.Http.Json;
using MemeUp.Api.Features.System;
using MemeUp.Api.Tests.Infrastructure;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class SystemEndpointsTests(ApiFactory api)
{
    [Fact]
    public async Task Info_returns_app_name()
    {
        var info = await api.CreateClient().GetFromJsonAsync<AppInfo>("/api/info");

        Assert.NotNull(info);
        Assert.Equal("MemeUp", info.Name);
    }
}
