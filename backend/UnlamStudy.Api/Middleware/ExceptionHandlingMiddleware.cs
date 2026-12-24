using System.Net.Mime;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Api.Middleware;

/// <summary>
/// Traduce las excepciones de dominio/aplicación a respuestas HTTP ProblemDetails.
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
        catch (Exception exception)
        {
            await WriteProblemAsync(context, exception);
        }
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        var (statusCode, title, detail) = exception switch
        {
            RateLimitException rateLimit => (
                StatusCodes.Status429TooManyRequests,
                "Demasiadas solicitudes",
                rateLimit.Message),
            EmailDeliveryException emailDelivery => (
                StatusCodes.Status503ServiceUnavailable,
                "Correo no disponible",
                emailDelivery.Message),
            ConflictException => (
                StatusCodes.Status409Conflict,
                "Conflicto",
                exception.Message),
            ForbiddenException => (
                StatusCodes.Status403Forbidden,
                "Acceso denegado",
                exception.Message),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Conflicto de versión",
                "El apunte cambió mientras se procesaba la operación. Recargá la página e intentá nuevamente."),
            BadHttpRequestException badRequest => (
                badRequest.StatusCode,
                badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "Solicitud demasiado grande"
                    : "Solicitud inválida",
                badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "La solicitud supera el tamaño máximo permitido."
                    : "La solicitud no tiene un formato válido."),
            DomainException => (
                StatusCodes.Status400BadRequest,
                "Regla de negocio violada",
                exception.Message),
            ArgumentNullException or ArgumentException or ArgumentOutOfRangeException => (
                StatusCodes.Status400BadRequest,
                "Solicitud inválida",
                "La solicitud no tiene un formato válido."),
            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "No autorizado",
                exception.Message),
            KeyNotFoundException => (
                StatusCodes.Status404NotFound,
                "Recurso no encontrado",
                exception.Message),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Error interno del servidor",
                "Ocurrió un error inesperado. Intentá nuevamente.")
        };

        var traceId = context.TraceIdentifier;
        var method = context.Request.Method;
        var path = context.Request.Path.ToString();
        var exceptionType = exception.GetType().Name;

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                exception,
                "Error no controlado. TraceId={TraceId} Method={Method} Path={Path} StatusCode={StatusCode} ExceptionType={ExceptionType}",
                traceId,
                method,
                path,
                statusCode,
                exceptionType);
        }
        else
        {
            _logger.LogWarning(
                "Error controlado. TraceId={TraceId} Method={Method} Path={Path} StatusCode={StatusCode} ExceptionType={ExceptionType} Message={Message}",
                traceId,
                method,
                path,
                statusCode,
                exceptionType,
                exception.Message);
        }

        if (exception is RateLimitException rateLimitException)
        {
            context.Response.Headers["Retry-After"] = rateLimitException.RetryAfterSeconds.ToString();
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = MediaTypeNames.Application.Json;
        context.Response.Headers.CacheControl = "no-store";

        var payload = JsonSerializer.Serialize(problem, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(payload);
    }
}
