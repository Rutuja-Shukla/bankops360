using BankOps360.Domain.Exceptions;
using Microsoft.AspNetCore.Antiforgery;

namespace BankOps360.API.Middleware;

/// <summary>
/// CSRF protection for cookie-authenticated write operations. The Angular client reads the
/// XSRF-TOKEN cookie and sends its value in the X-XSRF-TOKEN header. Login is exempt because the
/// caller is not authenticated yet.
/// </summary>
public class CsrfValidationMiddleware
{
    private static readonly string[] SafeMethods = { "GET", "HEAD", "OPTIONS", "TRACE" };

    private readonly RequestDelegate _next;

    public CsrfValidationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery)
    {
        var method = context.Request.Method;
        var path = context.Request.Path;

        var requiresValidation = !SafeMethods.Contains(method, StringComparer.OrdinalIgnoreCase)
                                 && context.User.Identity?.IsAuthenticated == true
                                 && !path.StartsWithSegments("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase)
                                 && !path.StartsWithSegments("/api/v1/auth/csrf", StringComparison.OrdinalIgnoreCase);

        if (requiresValidation)
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                throw new Domain.Exceptions.ValidationException("CSRF token is missing or invalid. Reload the page and try again.");
            }
        }

        await _next(context);
    }
}
