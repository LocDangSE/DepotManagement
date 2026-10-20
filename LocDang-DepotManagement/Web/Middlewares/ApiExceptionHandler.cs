using System.Net;
using CleanArchitecture.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Middlewares;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            DomainException domainException =>
                ((int)MapStatusCode(domainException.ErrorCode), domainException.ErrorCode, domainException.Message),
            KeyNotFoundException =>
                (StatusCodes.Status404NotFound, "NOT_FOUND", "Không tìm thấy tài nguyên yêu cầu."),
            UnauthorizedAccessException =>
                (StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "Yêu cầu xác thực tài khoản."),
            _ =>
                (StatusCodes.Status500InternalServerError, "SERVER_ERROR", "Đã xảy ra lỗi máy chủ không mong muốn.")
        };

        if (status >= StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled API error.");
        else
            logger.LogWarning(exception, "Handled API error {ErrorCode}.", title);

        httpContext.Response.StatusCode = status;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        }, cancellationToken);
        return true;
    }

    private static HttpStatusCode MapStatusCode(string errorCode) =>
        errorCode switch
        {
            ErrorCodes.AuthenticationFailed => HttpStatusCode.Unauthorized,
            ErrorCodes.InvalidContainerNumber or ErrorCodes.InvalidValue => HttpStatusCode.BadRequest,
            ErrorCodes.BusinessRule01 or ErrorCodes.BusinessRule02 or ErrorCodes.BusinessRule03 or ErrorCodes.BusinessRule04 or
            ErrorCodes.BusinessRule05 or ErrorCodes.BusinessRule06 or ErrorCodes.BusinessRule07 or ErrorCodes.BusinessRule08 or
            ErrorCodes.BusinessRule09 or ErrorCodes.BusinessRule10 or ErrorCodes.BusinessRule11 or ErrorCodes.BusinessRule12 or
            ErrorCodes.BusinessRule13 => HttpStatusCode.UnprocessableEntity,
            _ => HttpStatusCode.Conflict
        };
}
