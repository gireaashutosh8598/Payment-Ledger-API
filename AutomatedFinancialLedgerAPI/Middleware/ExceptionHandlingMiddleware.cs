using System.Net;
using AutomatedFinancialLedgerAPI.Application.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace AutomatedFinancialLedgerAPI.Middleware;

/// <summary>
/// Converts expected application failures into consistent RFC 7807 responses.
/// Unexpected failures are logged with a trace identifier without exposing
/// implementation details to API clients.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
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
        catch (Exception exception)
        {
            await WriteProblemDetailsAsync(context, exception);
        }
    }

    private async Task WriteProblemDetailsAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            _logger.LogError(exception, "Unhandled exception after the response started.");
            throw exception;
        }

        var (statusCode, title, detail) = exception switch
        {
            KeyNotFoundException =>
                ((int)HttpStatusCode.NotFound, "Resource not found", exception.Message),
            ConflictException or InsufficientFundsException =>
                ((int)HttpStatusCode.Conflict, "Request conflicts with current state", exception.Message),
            ArgumentException or InvalidOperationException =>
                ((int)HttpStatusCode.BadRequest, "Request could not be processed", exception.Message),
            UnauthorizedAccessException =>
                ((int)HttpStatusCode.Forbidden, "Forbidden", "You do not have permission to perform this operation."),
            _ =>
                ((int)HttpStatusCode.InternalServerError, "An unexpected error occurred", null)
        };

        if (statusCode >= 500)
            _logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                context.Request.Method, context.Request.Path);
        else
            _logger.LogWarning(exception, "Request failed with status code {StatusCode}", statusCode);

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
        problem.Extensions["traceId"] = context.TraceIdentifier;

        await context.Response.WriteAsJsonAsync(problem);
    }
}
