using System.Text.Json;
using FluentValidation;
using MesPlatform.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.API.Middleware;

public sealed class GlobalExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            _logger.LogWarning(
                exception,
                "The response has already started; the global exception middleware cannot write an error response. TraceId: {TraceId}",
                context.TraceIdentifier);
            throw exception;
        }

        context.Response.Clear();
        context.Response.ContentType = "application/problem+json";

        if (exception is ValidationException validationException)
        {
            _logger.LogWarning(
                "Validation failed for {Method} {Path}. TraceId: {TraceId}",
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier);

            var errors = validationException.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

            var validationProblem = new ValidationProblemDetails(errors)
            {
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                Title = "Validation Failed",
                Status = StatusCodes.Status400BadRequest,
                Detail = "One or more validation errors occurred.",
                Instance = context.Request.Path
            };
            validationProblem.Extensions["traceId"] = context.TraceIdentifier;
            validationProblem.Extensions["correlationId"] = context.Items["CorrelationId"]?.ToString() ?? context.TraceIdentifier;

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync(JsonSerializer.Serialize(validationProblem, JsonOptions));
            return;
        }

        var (statusCode, title, type, detail) = exception switch
        {
            NotFoundException notFound => (
                StatusCodes.Status404NotFound,
                "Resource Not Found",
                "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                notFound.Message),

            ConflictException conflict => (
                StatusCodes.Status409Conflict,
                "Conflict",
                "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                conflict.Message),

            BusinessRuleException businessRule => (
                StatusCodes.Status422UnprocessableEntity,
                "Business Rule Violation",
                "https://tools.ietf.org/html/rfc9110#section-15.5.21",
                businessRule.Message),

            UnauthorizedException unauthorized => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "https://tools.ietf.org/html/rfc9110#section-15.5.2",
                unauthorized.Message),

            ForbiddenException forbidden => (
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "https://tools.ietf.org/html/rfc9110#section-15.5.4",
                forbidden.Message),

            DbUpdateException dbUpdate when TryMapUniqueConstraintViolation(dbUpdate, out var conflictDetail) => (
                StatusCodes.Status409Conflict,
                "Kayıt çakışması.",
                "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                conflictDetail),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                "https://tools.ietf.org/html/rfc9110#section-15.6.1",
                _environment.IsDevelopment()
                    ? exception.ToString()
                    : "An unexpected error occurred. Please contact support with the traceId.")
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path}. TraceId: {TraceId}",
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier);
        }
        else
        {
            _logger.LogWarning(
                "Request {Method} {Path} failed with {StatusCode}: {Message}. TraceId: {TraceId}",
                context.Request.Method,
                context.Request.Path,
                statusCode,
                exception.Message,
                context.TraceIdentifier);
        }

        var problemDetails = new ProblemDetails
        {
            Type = type,
            Title = title,
            Status = statusCode,
            Detail = detail,
            Instance = context.Request.Path
        };
        problemDetails.Extensions["traceId"] = context.TraceIdentifier;
        problemDetails.Extensions["correlationId"] = context.Items["CorrelationId"]?.ToString() ?? context.TraceIdentifier;

        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsync(JsonSerializer.Serialize(problemDetails, JsonOptions));
    }

    private static bool TryMapUniqueConstraintViolation(DbUpdateException exception, out string detail)
    {
        var inner = exception.InnerException;
        var innerMessage = inner?.Message ?? string.Empty;

        var isUniqueViolation =
            inner is SqlException { Number: 2601 or 2627 }
            || innerMessage.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
            || innerMessage.Contains("Cannot insert duplicate key", StringComparison.OrdinalIgnoreCase)
            || innerMessage.Contains("UX_", StringComparison.OrdinalIgnoreCase)
            || innerMessage.Contains("IX_", StringComparison.OrdinalIgnoreCase);

        if (!isUniqueViolation)
        {
            detail = string.Empty;
            return false;
        }

        detail = innerMessage.Contains("UX_WorkOrders_MachineId_InProgress", StringComparison.OrdinalIgnoreCase)
            ? "Bu makinede zaten aktif (InProgress) bir iş emri bulunmaktadır."
            : "Aynı benzersiz değere sahip bir kayıt zaten mevcut.";

        return true;
    }
}
