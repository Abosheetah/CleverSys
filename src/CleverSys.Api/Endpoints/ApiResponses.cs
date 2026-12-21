using CleverSys.Api.Contracts;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>مخرجات موحّدة لكل النقاط — نفس شكل الخطأ في كل مكان.</summary>
public static class ApiResponses
{
    public static IResult Failure(string? message) => Results.Json(
        new ApiError(string.IsNullOrWhiteSpace(message) ? "حصل خطأ غير متوقع." : message),
        statusCode: StatusCodes.Status400BadRequest);

    public static IResult NotFound(string message) => Results.Json(
        new ApiError(message),
        statusCode: StatusCodes.Status404NotFound);

    public static IResult Unauthorized(string message) => Results.Json(
        new ApiError(message),
        statusCode: StatusCodes.Status401Unauthorized);

    public static IResult Forbidden(string message) => Results.Json(
        new ApiError(message),
        statusCode: StatusCodes.Status403Forbidden);

    public static IResult TooManyRequests(string message) => Results.Json(
        new ApiError(message),
        statusCode: StatusCodes.Status429TooManyRequests);

    /// <summary>زي SendAsync، بس لو الرسالة «غير موجود» بيرجع 404 بدل 400.</summary>
    public static async Task<IResult> SendOrNotFoundAsync<T>(IMediator mediator, IRequest<Result<T>> request, CancellationToken ct)
    {
        var result = await mediator.Send(request, ct);
        if (result.IsSuccess)
        {
            return Results.Ok(result.Value);
        }

        var message = string.IsNullOrWhiteSpace(result.Error) ? "العنصر غير موجود." : result.Error;
        return message.Contains("غير موجود", StringComparison.Ordinal) ? NotFound(message) : Failure(message);
    }

    /// <summary>بينفّذ استعلام MediatR ويرجّع 200 أو 400 حسب Result.</summary>
    public static async Task<IResult> SendAsync<T>(IMediator mediator, IRequest<Result<T>> request, CancellationToken ct)
    {
        var result = await mediator.Send(request, ct);
        return result.IsSuccess ? Results.Ok(result.Value) : Failure(result.Error);
    }
}
