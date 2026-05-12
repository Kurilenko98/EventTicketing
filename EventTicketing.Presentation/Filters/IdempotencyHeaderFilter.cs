using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EventTicketing.Presentation.Filters;

/// <summary>
/// Action filter that enforces the presence of the Idempotency-Key header for mutating requests.
/// </summary>
public class IdempotencyHeaderFilter : IAsyncActionFilter
{
    private const string HeaderName = "Idempotency-Key";
    private static readonly string[] ExcludedPaths = { "/api/auth/register", "/api/auth/login" };

    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {

        var requestPath = context.HttpContext.Request.Path.Value?.ToLower();
        if (ExcludedPaths.Contains(requestPath))
        {
            await next();
            return;
        }

        if (IsMutating(context.HttpContext.Request.Method) &&
    !context.HttpContext.Request.Headers.ContainsKey(HeaderName))
        {
            var problem = new ProblemDetails
            {
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                Title = "Idempotency key is required.",
                Status = StatusCodes.Status400BadRequest,
                Detail = $"Header '{HeaderName}' must be provided for mutating requests."
            };
            context.Result = new BadRequestObjectResult(problem);
            return;
        }

        await next();
    }

    private static bool IsMutating(string method) =>
    method.Equals(HttpMethods.Post, StringComparison.OrdinalIgnoreCase) ||
    method.Equals(HttpMethods.Put, StringComparison.OrdinalIgnoreCase) ||
    method.Equals(HttpMethods.Patch, StringComparison.OrdinalIgnoreCase) ||
    method.Equals(HttpMethods.Delete, StringComparison.OrdinalIgnoreCase);

}