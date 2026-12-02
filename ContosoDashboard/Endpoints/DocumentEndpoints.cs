using System.Net.Http.Headers;
using System.Security.Claims;
using ContosoDashboard.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ContosoDashboard.Endpoints;

public static class DocumentEndpoints
{
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var documents = endpoints.MapGroup("/documents")
            .RequireAuthorization();

        documents.MapGet("/{documentId:int}/download", DownloadAsync)
            .WithName("DownloadDocument")
            .WithSummary("Download an authorized document")
            .WithDescription("Returns the current document bytes after checking the signed-in user's current access.")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status503ServiceUnavailable);

        documents.MapGet("/{documentId:int}/preview", PreviewAsync)
            .WithName("PreviewDocument")
            .WithSummary("Preview an authorized PDF or image document")
            .WithDescription("Returns an authorized PDF, JPEG, or PNG inline; unsupported previews direct the user to download.")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)
            .Produces<ProblemDetails>(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    private static async Task<Results<FileStreamHttpResult, NotFound<ProblemDetails>, ProblemHttpResult>> DownloadAsync(
        int documentId,
        ClaimsPrincipal user,
        IDocumentService documents,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(user, out var userId))
        {
            return TypedResults.Problem(
                title: "Authentication required",
                detail: "Sign in before requesting document content.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await documents.GetContentAsync(documentId, userId, cancellationToken: cancellationToken);
        if (!result.Succeeded)
        {
            return ToErrorResult(result);
        }

        return TypedResults.Stream(
            result.Value!.Stream,
            result.Value.ContentType,
            fileDownloadName: result.Value.OriginalFileName,
            enableRangeProcessing: true);
    }

    private static async Task<Results<FileStreamHttpResult, NotFound<ProblemDetails>, ProblemHttpResult>> PreviewAsync(
        int documentId,
        ClaimsPrincipal user,
        IDocumentService documents,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(user, out var userId))
        {
            return TypedResults.Problem(
                title: "Authentication required",
                detail: "Sign in before requesting document content.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await documents.GetContentAsync(
            documentId,
            userId,
            preview: true,
            cancellationToken);
        if (!result.Succeeded)
        {
            return ToErrorResult(result);
        }

        var disposition = new ContentDispositionHeaderValue("inline")
        {
            FileNameStar = result.Value!.OriginalFileName
        };
        context.Response.Headers.ContentDisposition = disposition.ToString();

        return TypedResults.Stream(
            result.Value.Stream,
            result.Value.ContentType,
            enableRangeProcessing: true);
    }

    private static Results<FileStreamHttpResult, NotFound<ProblemDetails>, ProblemHttpResult> ToErrorResult<T>(
        DocumentOperationResult<T> result)
    {
        if (result.Status is DocumentOperationStatus.NotFound or DocumentOperationStatus.Forbidden)
        {
            return TypedResults.NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Document unavailable",
                Detail = "The requested document is unavailable."
            });
        }

        if (result.Status == DocumentOperationStatus.ValidationError)
        {
            return TypedResults.Problem(
                title: "Preview unavailable",
                detail: result.Message,
                statusCode: StatusCodes.Status415UnsupportedMediaType);
        }

        return TypedResults.Problem(
            title: "Document content unavailable",
            detail: result.Message,
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static bool TryGetUserId(ClaimsPrincipal user, out int userId) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out userId) && userId > 0;
}
