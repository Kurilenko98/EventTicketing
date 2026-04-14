using EventTicketing.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace EventTicketing.Presentation.Middleware;

public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
    private readonly IWebHostEnvironment _env;

    public GlobalExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionHandlerMiddleware> logger,
        IWebHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An unhandled exception occurred.");
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var traceId = context.TraceIdentifier;
        var problemDetails = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5",
            Title = "An error occurred while processing your request.",
            Status = (int)HttpStatusCode.InternalServerError,
            Detail = _env.IsDevelopment() ? exception.Message : "An internal server error occurred.",
            Instance = context.Request.Path,
            Extensions = { ["traceId"] = traceId }
        };

        switch (exception)
        {
            case EntityNotFoundException entityNotFound:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.5";
                problemDetails.Title = "Resource not found.";
                problemDetails.Status = (int)HttpStatusCode.NotFound;
                problemDetails.Detail = entityNotFound.Message;
                break;

            case BusinessRuleViolationException businessViolation:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
                problemDetails.Title = "Business rule violation.";
                problemDetails.Status = (int)HttpStatusCode.BadRequest;
                problemDetails.Detail = businessViolation.Message;
                break;

            case UnauthorizedDomainException unauthorizedDomain:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2";
                problemDetails.Title = "Access denied.";
                problemDetails.Status = (int)HttpStatusCode.Forbidden;
                problemDetails.Detail = unauthorizedDomain.Message;
                break;

            case FluentValidation.ValidationException validationException:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
                problemDetails.Title = "Validation failed.";
                problemDetails.Status = (int)HttpStatusCode.BadRequest;
                problemDetails.Detail = "One or more validation errors occurred.";
                problemDetails.Extensions["errors"] = validationException.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                break;

            case DbUpdateConcurrencyException:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10";
                problemDetails.Title = "Concurrency conflict.";
                problemDetails.Status = (int)HttpStatusCode.Conflict;
                problemDetails.Detail = "The resource was modified by another user. Please refresh and try again.";
                break;

            case KeyNotFoundException keyNotFound:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.5";
                problemDetails.Title = "Resource not found.";
                problemDetails.Status = (int)HttpStatusCode.NotFound;
                problemDetails.Detail = keyNotFound.Message;
                break;

            case UnauthorizedAccessException:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2";
                problemDetails.Title = "Unauthorized.";
                problemDetails.Status = (int)HttpStatusCode.Unauthorized;
                problemDetails.Detail = "You are not authorized to perform this action.";
                break;

            case InvalidOperationException invalidOp:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
                problemDetails.Title = "Invalid operation.";
                problemDetails.Status = (int)HttpStatusCode.BadRequest;
                problemDetails.Detail = invalidOp.Message;
                break;

            case ArgumentException argEx:
                problemDetails.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
                problemDetails.Title = "Invalid argument.";
                problemDetails.Status = (int)HttpStatusCode.BadRequest;
                problemDetails.Detail = argEx.Message;
                break;
        }

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = problemDetails.Status.Value;

        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var json = JsonSerializer.Serialize(problemDetails, options);
        await context.Response.WriteAsync(json);
    }
}