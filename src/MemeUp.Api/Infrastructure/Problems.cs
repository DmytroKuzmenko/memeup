using Microsoft.AspNetCore.Http.HttpResults;

namespace MemeUp.Api.Infrastructure;

/// <summary>RFC 9457 problem responses with stable <c>type</c> URIs the web client can switch on.</summary>
public static class Problems
{
    public const string TypePrefix = "https://memeup.de/problems/";

    public static ProblemHttpResult Create(int status, string type, string title, string detail) =>
        TypedResults.Problem(detail: detail, statusCode: status, title: title, type: TypePrefix + type);
}
