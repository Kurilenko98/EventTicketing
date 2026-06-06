using EventTicketing.Application.Common.Exceptions;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Presentation.ExceptionHandling;

/// <summary>
/// Centralized exception handler that maps domain exceptions to RFC 7807 Problem Details.
/// </summary>
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IProblemDetailsService _problemDetailsService;

    /// <summary>Initializes a new instance of the <see cref="GlobalExceptionHandler"/> class.</summary>
    public GlobalExceptionHandler(
        IWebHostEnvironment env,
        ILogger<GlobalExceptionHandler> logger,
        IProblemDetailsService problemDetailsService)
    {
        _env = env;
        _logger = logger;
        _problemDetailsService = problemDetailsService;
    }


    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Unhandled exception occurred in EventTicketing API.");

        var problemDetails = CreateProblemDetails(httpContext, exception);

        // Устанавливаем статус-код в Response перед вызовом TryWriteAsync
        httpContext.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });
    }

    private ProblemDetails CreateProblemDetails(HttpContext context, Exception exception)
    {
        var problemDetails = new ProblemDetails
        {
            Instance = context.Request.Path,
            Extensions = { ["traceId"] = context.TraceIdentifier }
        };

        // Базовые значения (500), которые будут переопределены в switch
        SetProblemDefaults(problemDetails, StatusCodes.Status500InternalServerError, "Internal Server Error");

        switch (exception)
        {
            case EntityNotFoundException ex:
                SetProblem(problemDetails, 404, "Resource not found", ex.Message, "15.5.5");
                break;

            case BusinessRuleViolationException ex:
                // Для конкурентных ситуаций можно расширить логику, но тесты ждут 400
                SetProblem(problemDetails, 400, "Business rule violation", ex.Message, "15.5.1");
                break;

            case ValidationException ex:
                {
                    SetProblem(problemDetails, 400, "Validation failed", "One or more validation errors occurred.", "15.5.1");
                    problemDetails.Extensions["errors"] = ex.Errors
                        .GroupBy(e => e.PropertyName)
                        .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                }
                break;

            case UnauthorizedAccessException ex:
                // Критично для AuthControllerTests
                SetProblem(problemDetails, 401, "Unauthorized", ex.Message, "15.5.2");
                break;

            case UnauthorizedDomainException ex:
                SetProblem(problemDetails, 403, "Access denied", ex.Message, "15.5.2");
                break;

            case DbUpdateConcurrencyException:
                SetProblem(problemDetails, 409, "Concurrency conflict", "The resource was modified by another user.", "15.5.10");
                break;

            case ArgumentException or InvalidOperationException:
                SetProblem(problemDetails, 400, "Bad request", exception.Message, "15.5.1");
                break;
            case IdempotencyConflictException ex:
                SetProblem(problemDetails, 409, "Conflict", ex.Message, "15.5.10");
                context.Response.Headers["Retry-After"] = "2";
                break;
            case ResourceNotFoundException ex:
                SetProblem(problemDetails, 404, "Resource not found", ex.Message, "15.5.5");
                break;
            case ServiceUnavailableException ex:
                SetProblem(problemDetails, 503, "Service Unavailable", ex.Message, "15.6.4");
                break;
            case IdentityOperationException ex:
                {
                    bool isDuplicate = ex.Errors.Keys.Any(code =>
                        code.Contains("Duplicate", StringComparison.OrdinalIgnoreCase) ||
                        code.Contains("AlreadyInRole", StringComparison.OrdinalIgnoreCase));

                    int status = isDuplicate ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
                    string title = isDuplicate ? "Conflict" : "Identity Operation Failed";

                    SetProblem(problemDetails, status, title, ex.Message, "15.5.1");
                    problemDetails.Extensions["errors"] = ex.Errors;
                }
                break;


            default:
                problemDetails.Detail = _env.IsDevelopment() ? exception.Message : "An unexpected error occurred.";
                break;
        }

        return problemDetails;
    }

    private void SetProblemDefaults(ProblemDetails pd, int status, string title)
    {
        pd.Status = status;
        pd.Title = title;
        pd.Type = $"https://tools.ietf.org/html/rfc9110#section-15.6.1";
    }

    private static void SetProblem(ProblemDetails pd, int status, string title, string detail, string rfcSection)
    {
        pd.Status = status;
        pd.Title = title;
        pd.Detail = detail;
        pd.Type = $"https://tools.ietf.org/html/rfc9110#section-{rfcSection}";
    }
}