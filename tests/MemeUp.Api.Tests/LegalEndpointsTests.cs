using System.Net.Http.Json;
using MemeUp.Api.Features.System;
using MemeUp.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace MemeUp.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class LegalEndpointsTests(ApiFactory api)
{
    [Fact]
    public async Task Without_configuration_nothing_is_invented()
    {
        var info = await api.CreateClient().GetFromJsonAsync<LegalInfo>("/api/legal");

        Assert.NotNull(info);
        Assert.Null(info.OperatorName);
        Assert.Null(info.Email);
        Assert.Null(info.Address);
        Assert.Null(info.HostingProvider);
        Assert.Empty(info.AnswerGradingHosts);
        Assert.Null(info.TracingHost);
    }

    [Fact]
    public async Task Shows_the_operator_and_leaves_out_a_blank_address()
    {
        var info = await ReadAsync(
            ("Legal:OperatorName", "Erika Mustermann"), ("Legal:Email", "kontakt@example.de"), ("Legal:Address", " "),
            ("Legal:HostingProvider", "Example Hosting GmbH"));

        Assert.Equal("Erika Mustermann", info.OperatorName);
        Assert.Equal("kontakt@example.de", info.Email);
        Assert.Null(info.Address);
        Assert.Equal("Example Hosting GmbH", info.HostingProvider);
    }

    [Fact]
    public async Task Names_every_host_that_can_receive_free_answers_and_no_other()
    {
        var info = await ReadAsync(
            ("AI:Providers:first:Endpoint", "https://first.example/v1"), ("AI:Providers:first:ApiKey", "secret-key"),
            ("AI:Providers:second:Endpoint", "https://second.example/v1"),
            ("AI:Providers:unrelated:Endpoint", "https://unrelated.example/v1"),
            ("AI:Features:AnswerGrading:Provider", "first"), ("AI:Features:AnswerGrading:Model", "m"),
            ("AI:Features:AnswerGrading:Fallback:Provider", "second"), ("AI:Features:AnswerGrading:Fallback:Model", "m"),
            ("AI:Features:CardGeneration:Provider", "unrelated"), ("AI:Features:CardGeneration:Model", "m"));

        Assert.Equal(["first.example", "second.example"], info.AnswerGradingHosts);
    }

    [Fact]
    public async Task Names_Langfuse_only_when_it_is_switched_on()
    {
        var info = await ReadAsync(("Langfuse:PublicKey", "pk-test"), ("Langfuse:SecretKey", "sk-test"));

        Assert.Equal("cloud.langfuse.com", info.TracingHost);
    }

    private async Task<LegalInfo> ReadAsync(params (string Key, string Value)[] settings)
    {
        using var configured = api.WithWebHostBuilder(b =>
        {
            foreach (var (key, value) in settings)
            {
                b.UseSetting(key, value);
            }
        });
        return (await configured.CreateClient().GetFromJsonAsync<LegalInfo>("/api/legal"))!;
    }
}
