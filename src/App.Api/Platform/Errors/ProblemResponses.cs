using Microsoft.AspNetCore.Mvc;

namespace App.Api.Platform.Errors;

/// <summary>Every error leaves the API as RFC 7807 problem details with a plain-words message in "detail".</summary>
public static class ProblemResponses
{
    public static Task WriteAsync(HttpContext context, int statusCode, string detail)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = statusCode, Title = Title(statusCode), Detail = detail },
            options: null,
            contentType: "application/problem+json");
    }

    public static IResult Conflict(string detail) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status409Conflict, title: Title(StatusCodes.Status409Conflict));

    public static IResult Forbidden(string detail) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status403Forbidden, title: "Not allowed.");

    public static IResult NotFound(string detail) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status404NotFound, title: Title(StatusCodes.Status404NotFound));

    public static IResult Validation(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] }, detail: message);

    private static string Title(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "The request isn't valid.",
        StatusCodes.Status401Unauthorized => "Not signed in.",
        StatusCodes.Status403Forbidden => "Not allowed.",
        StatusCodes.Status404NotFound => "Not found.",
        StatusCodes.Status409Conflict => "Not possible right now.",
        _ => "Something went wrong.",
    };
}