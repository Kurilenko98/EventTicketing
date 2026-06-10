using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EventTicketing.Presentation.Filters;

/// <summary>
/// Action filter that enforces the presence of the <c>Idempotency-Key</c> header
/// on mutating endpoints. Returns a standardized RFC 7807 Problem Details response
/// if the header is missing or blank.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireIdempotencyKeyAttribute : Attribute, IAsyncActionFilter
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <inheritdoc/>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.Request.Headers.TryGetValue(IdempotencyKeyHeader, out var headerValue) ||
            string.IsNullOrWhiteSpace(headerValue))
        {
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                Title = "Missing Idempotency Key",
                Detail = $"The '{IdempotencyKeyHeader}' header is strictly required for this state-changing operation."
            };

            context.Result = new BadRequestObjectResult(problemDetails);
            return;
        }

        await next();
    }
}