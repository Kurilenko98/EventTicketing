// File: \EventTicketing.Presentation\ExceptionHandling\GlobalExceptionHandler.cs

using EventTicketing.Application.Common.Exceptions;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Presentation.ExceptionHandling;

/// <summary>
/// Centralized exception handler that maps domain and system exceptions to RFC 7807 Problem Details.
/// </summary>
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IProblemDetailsService _problemDetailsService;

    private const int Status499ClientClosedRequest = 499;

    /// <summary>
    /// Initializes a new instance of the <see cref="GlobalExceptionHandler"/> class.
    /// </summary>
    /// <param name="env">The web host environment.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="problemDetailsService">The service for writing problem details.</param>
    public GlobalExceptionHandler(
        IWebHostEnvironment env,
        ILogger<GlobalExceptionHandler> logger,
        IProblemDetailsService problemDetailsService)
    {
        _env = env ?? throw new ArgumentNullException(nameof(env));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _problemDetailsService = problemDetailsService ?? throw new ArgumentNullException(nameof(problemDetailsService));
    }

    /// <summary>
    /// Handles the exception by logging, applying response modifiers, and writing a problem details response.
    /// </summary>
    /// <param name="httpContext">The current HTTP context.</param>
    /// <param name="exception">The exception to handle.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if the exception was handled successfully, otherwise false.</returns>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // 1. Log appropriately based on exception type
        if (exception is OperationCanceledException or TaskCanceledException)
        {
            _logger.LogInformation("HTTP request was cancelled by the client or upstream timeout. Path: {Path}", httpContext.Request.Path);
        }
        else
        {
            _logger.LogError(exception, "An unhandled exception occurred while processing the request. Path: {Path}", httpContext.Request.Path);
        }

        // 2. Apply any response modifiers (e.g. headers) before generating ProblemDetails
        ApplyResponseModifiers(httpContext, exception);

        // 3. Build ProblemDetails
        var problemDetails = CreateProblemDetails(httpContext, exception);
        httpContext.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        // 4. Write the RFC 7807 response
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

        // Set defaults for unexpected system failures
        SetProblemDefaults(problemDetails, StatusCodes.Status500InternalServerError, "Internal Server Error", "15.6.1");

        switch (exception)
        {
            case EntityNotFoundException or ResourceNotFoundException:
                SetProblem(problemDetails, StatusCodes.Status404NotFound, "Resource not found", exception.Message, "15.5.5");
                break;

            case BusinessRuleViolationException:
                SetProblem(problemDetails, StatusCodes.Status400BadRequest, "Business rule violation", exception.Message, "15.5.1");
                break;

            case ValidationException ex:
                SetProblem(problemDetails, StatusCodes.Status400BadRequest, "Validation failed", "One or more validation errors occurred.", "15.5.1");
                problemDetails.Extensions["errors"] = ex.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                break;

            case UnauthorizedAccessException:
                SetProblem(problemDetails, StatusCodes.Status401Unauthorized, "Unauthorized", exception.Message, "15.5.2");
                break;

            case UnauthorizedDomainException:
                SetProblem(problemDetails, StatusCodes.Status403Forbidden, "Access denied", exception.Message, "15.5.4");
                break;

            case DbUpdateConcurrencyException:
                SetProblem(problemDetails, StatusCodes.Status409Conflict, "Concurrency conflict", "The resource was modified by another user.", "15.5.10");
                break;

            case IdempotencyConflictException:
                SetProblem(problemDetails, StatusCodes.Status409Conflict, "Conflict", exception.Message, "15.5.10");
                break;

            case ServiceUnavailableException:
                SetProblem(problemDetails, StatusCodes.Status503ServiceUnavailable, "Service Unavailable", exception.Message, "15.6.4");
                break;

            case OperationCanceledException or TaskCanceledException:
                SetProblem(problemDetails, Status499ClientClosedRequest, "Client Closed Request", "The operation was cancelled by the client.", "15.5.1");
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
                // Hide internal details on production; on development provide the message but not the stack trace.
                problemDetails.Detail = _env.IsDevelopment() ? exception.Message : "An unexpected error occurred.";
                break;
        }

        return problemDetails;
    }

    /// <summary>
    /// Applies necessary HTTP response modifications based on the exception type.
    /// </summary>
    private static void ApplyResponseModifiers(HttpContext context, Exception exception)
    {
        if (exception is IdempotencyConflictException)
        {
            context.Response.Headers["Retry-After"] = "2";
        }
    }

    private static void SetProblemDefaults(ProblemDetails pd, int status, string title, string rfcSection)
    {
        pd.Status = status;
        pd.Title = title;
        pd.Type = $"https://tools.ietf.org/html/rfc9110#section-{rfcSection}";
    }

    private static void SetProblem(ProblemDetails pd, int status, string title, string detail, string rfcSection)
    {
        pd.Status = status;
        pd.Title = title;
        pd.Detail = detail;
        pd.Type = $"https://tools.ietf.org/html/rfc9110#section-{rfcSection}";
    }
}