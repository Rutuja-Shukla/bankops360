using System.Diagnostics;
using BankOps360.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace BankOps360.API.Middleware;

/// <summary>
/// Converts domain exceptions into RFC 7807 ProblemDetails responses. Unexpected exceptions are
/// logged and returned as a generic 500 response without stack traces or internal details.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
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
        catch (BusinessRuleException ex)
        {
            _logger.LogWarning("Business rule violation on {Method} {Path}: {Message}", context.Request.Method, context.Request.Path, ex.Message);
            await WriteProblemAsync(context, ex.StatusCode, TitleFor(ex.StatusCode), ex.Message);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client disconnected; nothing to return.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError,
                "An unexpected error occurred", "The server could not complete the request. Try again later.");
        }
    }

    private static string TitleFor(int statusCode) => statusCode switch
    {
        400 => "The request is not valid",
        403 => "Forbidden",
        404 => "Not found",
        409 => "Conflict with the current state of the resource",
        _ => "Request failed"
    };

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string title, string detail)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

        await context.Response.WriteAsJsonAsync(problem);
    }
}
