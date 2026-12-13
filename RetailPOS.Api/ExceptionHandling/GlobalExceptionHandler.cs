
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace RetailPOS.Api.ExceptionHandling;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // 1. Ghi chi tiết lỗi vào Backend log
        _logger.LogError(
            exception,
            "Unhandled API error. TraceId: {TraceId}, Path: {Path}",
            httpContext.TraceIdentifier,
            httpContext.Request.Path);

        // Không thể thay response nếu đã bắt đầu gửi
        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        // 2. Không cho cache phản hồi lỗi
        httpContext.Response.Headers.CacheControl = "no-store";

        // 3. Trả thông báo an toàn cho Client
        var problem = Results.Problem(
            statusCode: StatusCodes.Status500InternalServerError,
            title: "Internal Server Error",
            detail: "An unexpected error occurred. " +
                    "Please contact support using the traceId.",
            extensions: new Dictionary<string, object?>
            {
                ["traceId"] = httpContext.TraceIdentifier
            });

        await problem.ExecuteAsync(httpContext);

        // 4. Xác nhận ngoại lệ đã được xử lý
        return true;
    }
}
