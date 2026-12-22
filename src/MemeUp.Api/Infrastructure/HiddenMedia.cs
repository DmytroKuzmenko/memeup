using MemeUp.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MemeUp.Api.Infrastructure;

/// <summary>
/// Whether a stored image belongs to a hidden Meme. Media files are served as static files, so this check runs in
/// front of them; answers are cached briefly and forgotten as soon as this process hides or restores a Meme.
/// </summary>
public sealed class HiddenMedia(IMemoryCache cache, IServiceScopeFactory scopes)
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    public async Task<bool> IsHiddenAsync(string url, CancellationToken ct) =>
        await cache.GetOrCreateAsync(Key(url), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            entry.Size = 1;
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MemeUpDbContext>();
            return await db.Memes.AnyAsync(m => m.HiddenAt != null && (m.ImageUrl == url || m.OriginalImageUrl == url || m.FallbackImageUrl == url), ct);
        });

    public void Forget(params string?[] urls)
    {
        ArgumentNullException.ThrowIfNull(urls);
        foreach (var url in urls)
        {
            if (url is not null)
            {
                cache.Remove(Key(url));
            }
        }
    }

    private static string Key(string url) => "hidden-media:" + url;
}
