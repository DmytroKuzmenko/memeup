using System.Net.Http.Json;
using MemeUp.Api.Features.System;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MemeUp.Api.Tests;

public sealed class SystemEndpointsTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Info_returns_app_name()
    {
        using var client = factory.WithWebHostBuilder(b =>
                b.UseSetting("ConnectionStrings:memeup", "Host=localhost;Database=memeup"))
            .CreateClient();

        var info = await client.GetFromJsonAsync<AppInfo>("/api/info");

        Assert.NotNull(info);
        Assert.Equal("MemeUp", info.Name);
    }
}
