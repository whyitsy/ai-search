using AiSearch.Api.Exceptions;
using AiSearch.Api.Models;

namespace AiSearch.Api.Middleware;

/// <summary>Maps expected and unexpected failures to the contract's <c>{"code","message"}</c> shape.</summary>
public sealed class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogDebug(
                "Request aborted by client: {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }
        catch (ApiException exception) when (!context.Response.HasStarted)
        {
            _logger.LogWarning(
                "API error {Code} ({Status}) for {Method} {Path}: {Message}",
                exception.Code,
                exception.StatusCode,
                context.Request.Method,
                context.Request.Path,
                exception.Message);
            context.Response.StatusCode = exception.StatusCode;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse(exception.Code, exception.Message),
                context.RequestAborted);
        }
        catch (BadHttpRequestException exception) when (!context.Response.HasStarted)
        {
            _logger.LogWarning(exception, "Malformed request body");
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse("invalid_request", "请求体格式不正确"),
                context.RequestAborted);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
            if (context.Response.HasStarted)
            {
                context.Abort();
                return;
            }

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse("internal_error", "服务器内部错误"),
                context.RequestAborted);
        }
    }
}
