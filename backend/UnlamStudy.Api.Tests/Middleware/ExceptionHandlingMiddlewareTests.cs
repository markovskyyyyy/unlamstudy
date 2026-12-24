using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using UnlamStudy.Api.Middleware;
using UnlamStudy.Api.Tests.TestDoubles;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Api.Tests.Middleware;

public class ExceptionHandlingMiddlewareTests
{
    private static DefaultHttpContext CreateContext(string method, string path, string traceId)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.TraceIdentifier = traceId;
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<JsonDocument> ReadJsonBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(
            context.Response.Body,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        return JsonDocument.Parse(body);
    }

    [Fact]
    public async Task InvokeAsync_WhenForbiddenExceptionThrown_ShouldReturn403ProblemDetails()
    {
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new ForbiddenException("Solo podés ver el progreso compartido de amigos aceptados."),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/friends/test/progress";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            context.Response.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        problem.Should().NotBeNull();
        problem!.Status.Should().Be(StatusCodes.Status403Forbidden);
        problem.Detail.Should().Contain("amigos aceptados");
    }

    [Fact]
    public async Task InvokeAsync_WhenConflictExceptionThrown_ShouldReturn409ProblemDetails()
    {
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new ConflictException("Ya sos amigo de este estudiante."),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/friends/requests";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            context.Response.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        problem.Should().NotBeNull();
        problem!.Status.Should().Be(StatusCodes.Status409Conflict);
        problem.Detail.Should().Contain("Ya sos amigo");
    }

    [Fact]
    public async Task InvokeAsync_WithUnhandledException_ShouldReturnGenericErrorAndLogTraceMetadata()
    {
        var logger = new CapturingLogger<ExceptionHandlingMiddleware>();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new InvalidOperationException("Fuga interna: Password=secreto-smtp"),
            logger);
        var context = CreateContext("POST", "/api/resources", "trace-500-abc");

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        context.Response.ContentType.Should().Be("application/json");
        using var document = await ReadJsonBodyAsync(context);
        var root = document.RootElement;
        root.GetProperty("status").GetInt32().Should().Be(500);
        root.GetProperty("title").GetString().Should().Be("Error interno del servidor");
        root.GetProperty("detail").GetString().Should().Be("Ocurrió un error inesperado. Intentá nuevamente.");
        root.GetProperty("instance").GetString().Should().Be("/api/resources");

        var serialized = document.RootElement.GetRawText();
        serialized.Should().NotContain("secreto-smtp");
        serialized.Should().NotContain("Fuga interna");

        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Exception.Should().BeOfType<InvalidOperationException>();
        entry.Message.Should().Contain("TraceId=trace-500-abc");
        entry.Message.Should().Contain("Method=POST");
        entry.Message.Should().Contain("Path=/api/resources");
        entry.Message.Should().Contain("StatusCode=500");
    }

    [Fact]
    public async Task InvokeAsync_WithUnauthorizedAccessException_ShouldKeepControlledMessageAndLogMetadata()
    {
        var logger = new CapturingLogger<ExceptionHandlingMiddleware>();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new UnauthorizedAccessException("Las credenciales ingresadas son inválidas."),
            logger);
        var context = CreateContext("POST", "/api/auth/login", "trace-401-def");

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        using var document = await ReadJsonBodyAsync(context);
        var root = document.RootElement;
        root.GetProperty("status").GetInt32().Should().Be(401);
        root.GetProperty("title").GetString().Should().Be("No autorizado");
        root.GetProperty("detail").GetString().Should().Be("Las credenciales ingresadas son inválidas.");

        var serialized = document.RootElement.GetRawText();
        serialized.Should().NotContain("UsuarioInexistente");
        serialized.Should().NotContain("ContrasenaIncorrecta");
        serialized.Should().NotContain("juan.perez@alumno.unlam.edu.ar");

        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Message.Should().Contain("TraceId=trace-401-def");
        entry.Message.Should().Contain("Method=POST");
        entry.Message.Should().Contain("Path=/api/auth/login");
        entry.Message.Should().Contain("StatusCode=401");
    }

    [Fact]
    public async Task InvokeAsync_WithRateLimitException_ShouldKeepProblemDetailsAndLogMetadata()
    {
        var logger = new CapturingLogger<ExceptionHandlingMiddleware>();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new RateLimitException("Demasiados intentos.", 42),
            logger);
        var context = CreateContext("POST", "/api/auth/login", "trace-429-ghi");

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        using var document = await ReadJsonBodyAsync(context);
        var root = document.RootElement;
        root.GetProperty("status").GetInt32().Should().Be(429);
        root.GetProperty("detail").GetString().Should().Be("Demasiados intentos.");

        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Message.Should().Contain("TraceId=trace-429-ghi");
        entry.Message.Should().Contain("Method=POST");
        entry.Message.Should().Contain("Path=/api/auth/login");
        entry.Message.Should().Contain("StatusCode=429");
    }
}
