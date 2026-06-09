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

    // Константа для нестандартного, но общепринятого статус-кода обрыва соединения клиентом (Nginx-style)
    private const int Status499ClientClosedRequest = 499;

    public GlobalExceptionHandler(
        IWebHostEnvironment env,
        ILogger<GlobalExceptionHandler> logger,
        IProblemDetailsService problemDetailsService)
    {
        _env = env ?? throw new ArgumentNullException(nameof(env));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _problemDetailsService = problemDetailsService ?? throw new ArgumentNullException(nameof(problemDetailsService));
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // 1. Изолируем логирование отмены запроса, чтобы не загрязнять продакшн-логи ложными Error-стектрейсами
        if (exception is OperationCanceledException or TaskCanceledException)
        {
            _logger.LogInformation("HTTP request was cancelled by the client or upstream timeout. Path: {Path}", httpContext.Request.Path);
        }
        else
        {
            _logger.LogError(exception, "An unhandled exception occurred while processing the request. Path: {Path}", httpContext.Request.Path);
        }

        // 2. Извлекаем заголовки до генерации ProblemDetails (Чистота архитектуры)
        ApplyResponseModifiers(httpContext, exception);

        // 3. Формируем ProblemDetails
        var problemDetails = CreateProblemDetails(httpContext, exception);
        httpContext.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        // 4. Записываем RFC-ответ в поток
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

        // Задаем дефолтные значения для непредсказуемых системных сбоев
        SetProblemDefaults(problemDetails, StatusCodes.Status500InternalServerError, "Internal Server Error", "15.6.1");

        switch (exception)
        {
            // Избавление от дублирования через C# OR-pattern matching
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
                // Системные ошибки скрывают детали на проде. На деве выводим текст сообщения (без стектрейса ради безопасности логов).
                problemDetails.Detail = _env.IsDevelopment() ? exception.Message : "An unexpected error occurred.";
                break;
        }

        return problemDetails;
    }

    /// <summary>
    /// HTTP response mutator. Called strictly within the context of the response processing lifecycle, isolating the SRP.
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