using Microsoft.Extensions.Options;

namespace MemeUp.AI.Routing;

/// <summary>Fails start-up on routes that point at a provider that is not configured.</summary>
internal sealed class AiOptionsValidator : IValidateOptions<AiOptions>
{
    public ValidateOptionsResult Validate(string? name, AiOptions options)
    {
        var failures = new List<string>();

        foreach (var (providerName, provider) in options.Providers)
        {
            if (provider.Endpoint is not { IsAbsoluteUri: true })
            {
                failures.Add($"AI:Providers:{providerName}:Endpoint must be an absolute URL.");
            }
        }

        foreach (var (feature, route) in options.Features)
        {
            if (string.IsNullOrWhiteSpace(route.Model))
            {
                failures.Add($"AI:Features:{feature}:Model is required.");
            }

            if (!options.Providers.ContainsKey(route.Provider))
            {
                failures.Add($"AI:Features:{feature}:Provider '{route.Provider}' is not configured under AI:Providers.");
            }

            if (route.Fallback is { } fallback)
            {
                if (!options.Providers.ContainsKey(fallback.Provider))
                {
                    failures.Add($"AI:Features:{feature}:Fallback:Provider '{fallback.Provider}' is not configured under AI:Providers.");
                }

                if (string.IsNullOrWhiteSpace(fallback.Model))
                {
                    failures.Add($"AI:Features:{feature}:Fallback:Model is required.");
                }
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
