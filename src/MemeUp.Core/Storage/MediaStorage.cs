using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace MemeUp.Core.Storage;

public sealed class MediaOptions
{
    public const string SectionName = "Media";

    /// <summary>Directory for stored files. Relative paths resolve against the process working directory.</summary>
    public string RootPath { get; set; } = "media";

    /// <summary>URL path the files are served under.</summary>
    public string PublicPath { get; set; } = "/media";

    public long MaxBytes { get; set; } = 5 * 1024 * 1024;
}

public sealed record StoredMedia(string Url, string FileName, string ContentType, long Length);

public enum MediaRejection
{
    Empty,
    TooLarge,
    UnsupportedFormat,
}

public sealed record MediaSaveResult(StoredMedia? Media, MediaRejection? Rejection);

/// <summary>
/// Content-addressed media store: a file's name is the SHA-256 of its bytes, so identical uploads deduplicate
/// and URLs can be cached forever. Media is never committed to the repository (ADR-0003).
/// </summary>
public interface IMediaStorage
{
    Task<MediaSaveResult> SaveImageAsync(Stream content, CancellationToken ct);

    /// <summary>Reads a stored file back by its public URL (<c>/media/…</c>); null if it is not ours or missing.</summary>
    Task<(byte[] Bytes, string ContentType)?> ReadAsync(string url, CancellationToken ct);

    /// <summary>Deletes a stored file by its public URL. Returns false if it is not ours or already gone.</summary>
    bool Delete(string url);
}

public sealed class LocalMediaStorage(IOptions<MediaOptions> options) : IMediaStorage
{
    private readonly MediaOptions _options = options.Value;

    public string RootPath => Path.GetFullPath(_options.RootPath);

    public async Task<MediaSaveResult> SaveImageAsync(Stream content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        // Read at most MaxBytes + 1 so oversized uploads are rejected without buffering them fully.
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > _options.MaxBytes)
            {
                return new MediaSaveResult(null, MediaRejection.TooLarge);
            }
        }

        if (buffer.Length == 0)
        {
            return new MediaSaveResult(null, MediaRejection.Empty);
        }

        var bytes = buffer.GetBuffer().AsMemory(0, (int)buffer.Length);
        var extension = ImageFormat.DetectExtension(bytes.Span[..Math.Min(bytes.Length, ImageFormat.SignatureLength)]);
        if (extension is null)
        {
            return new MediaSaveResult(null, MediaRejection.UnsupportedFormat);
        }

        var fileName = Convert.ToHexStringLower(SHA256.HashData(bytes.Span)) + extension;
        Directory.CreateDirectory(RootPath);
        var path = Path.Combine(RootPath, fileName);

        if (!File.Exists(path))
        {
            // Write to a temp file and move, so readers never see a half-written file.
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(temp, bytes, ct).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
        }

        var url = $"{_options.PublicPath.TrimEnd('/')}/{fileName}";
        return new MediaSaveResult(new StoredMedia(url, fileName, ImageFormat.ContentTypeFor(extension), bytes.Length), null);
    }

    public async Task<(byte[] Bytes, string ContentType)?> ReadAsync(string url, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(url);
        var path = PathFor(url);
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        return (await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false), ImageFormat.ContentTypeFor(Path.GetExtension(path)));
    }

    public bool Delete(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var path = PathFor(url);
        if (path is null || !File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    /// <summary>The file behind a public URL; null unless it is a plain content-addressed name (no directories, no traversal).</summary>
    public string? PathFor(string url)
    {
        var prefix = _options.PublicPath.TrimEnd('/') + "/";
        if (!url.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var fileName = url[prefix.Length..];
        if (fileName.Length == 0 || fileName != Path.GetFileName(fileName) || fileName.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        return Path.Combine(RootPath, fileName);
    }
}
