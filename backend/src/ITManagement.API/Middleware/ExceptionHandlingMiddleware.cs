using System.Text.Json;
using ITManagement.API.Responses;
using ITManagement.Application.Common.Exceptions;
using ITManagement.Domain.Exceptions;

namespace ITManagement.API.Middleware;

/// <summary>
/// Middleware xử lý ngoại lệ toàn cục — chuyển mọi exception thành <see cref="ApiResponse"/> chuẩn camelCase.
/// Ẩn thông tin chi tiết/stack trace trên môi trường production.
/// </summary>
public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger,
    IHostEnvironment env)
{
    private static readonly JsonSerializerOptions CamelCaseJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Chuyển tiếp yêu cầu HTTP và bắt ngoại lệ chưa được xử lý.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        logger.LogError(exception, "Ngoại lệ chưa được xử lý: {Message}", exception.Message);

        context.Response.ContentType = "application/json";

        (int statusCode, string message, IReadOnlyDictionary<string, string[]>? errors) = exception switch
        {
            SimulationException se => (
                se.StatusCode,
                se.Message,
                new Dictionary<string, string[]> { ["code"] = [se.Code] }),
            AuthenticationRequiredException => (StatusCodes.Status401Unauthorized, exception.Message, null),
            NotFoundException => (StatusCodes.Status404NotFound, exception.Message, null),
            UnauthorizedException => (StatusCodes.Status403Forbidden, exception.Message, null),
            ValidationException ve => (StatusCodes.Status422UnprocessableEntity, exception.Message, ve.Errors),
            QuotaExceededException => (StatusCodes.Status413RequestEntityTooLarge, exception.Message, null),
            BusinessRuleException => (StatusCodes.Status400BadRequest, exception.Message, null),
            _ => (
                StatusCodes.Status500InternalServerError,
                env.IsDevelopment() ? exception.Message : "Đã xảy ra lỗi nội bộ. Vui lòng thử lại sau.",
                null)
        };

        context.Response.StatusCode = statusCode;

        var payload = ApiResponse.Fail(message, errors);
        var json = JsonSerializer.Serialize(payload, CamelCaseJsonOptions);
        await context.Response.WriteAsync(json);
    }
}
