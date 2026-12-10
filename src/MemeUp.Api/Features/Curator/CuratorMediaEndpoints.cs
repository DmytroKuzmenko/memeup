using MemeUp.Core.Storage;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MemeUp.Api.Features.Curator;

internal static class CuratorMediaEndpoints
{
    /// <summary>Stores an image (PNG, JPEG, WebP, GIF), detected by its bytes, never by name or declared type.</summary>
    public static async Task<Results<Created<MediaDto>, ProblemHttpResult>> Upload(
        IFormFile file, IMediaStorage storage, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var result = await storage.SaveImageAsync(stream, ct);

        return result switch
        {
            { Media: { } media } => TypedResults.Created(media.Url, new MediaDto(media.Url, media.ContentType, media.Length)),
            { Rejection: MediaRejection.TooLarge } => CuratorProblems.MediaRejected(
                StatusCodes.Status413PayloadTooLarge, "media-too-large", "The file is larger than the allowed maximum."),
            { Rejection: MediaRejection.UnsupportedFormat } => CuratorProblems.MediaRejected(
                StatusCodes.Status415UnsupportedMediaType, "media-unsupported", "Only PNG, JPEG, WebP and GIF images are accepted."),
            _ => CuratorProblems.MediaRejected(StatusCodes.Status400BadRequest, "media-empty", "The file is empty."),
        };
    }
}
