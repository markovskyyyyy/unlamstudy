using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using UnlamStudy.Api.Authentication;
using UnlamStudy.Api.BackgroundServices;
using UnlamStudy.Api.Configuration;
using UnlamStudy.Api.Diagnostics;
using UnlamStudy.Api.Health;
using UnlamStudy.Api.Middleware;
using UnlamStudy.Application;
using UnlamStudy.Application.Abstractions.Diagnostics;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Exams;
using UnlamStudy.Application.Dtos.Guides;
using UnlamStudy.Application.Logging;
using UnlamStudy.Application.Seed;
using UnlamStudy.Application.Settings;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exams;
using UnlamStudy.Domain.Guides;
using UnlamStudy.Infrastructure;
using UnlamStudy.Infrastructure.Persistence;
using UnlamStudy.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

// Configuración local no versionada (cadena de conexión, credenciales SMTP de prueba, etc.).
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
}

// Render inyecta PORT; Kestrel no lo lee automáticamente.
var renderPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(renderPort) && int.TryParse(renderPort, out var parsedPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{parsedPort}");
}

// Límite global de body para evitar que un JSON gigante consuma memoria.
// Se puede ajustar con Limits__MaxRequestBodyBytes (por defecto 4 MiB).
var maxRequestBodyBytes = builder.Configuration.GetValue<long?>("Limits:MaxRequestBodyBytes")
    ?? 4L * 1024 * 1024;

if (maxRequestBodyBytes < 64 * 1024)
{
    throw new InvalidOperationException("'Limits:MaxRequestBodyBytes' debe ser al menos 65536.");
}

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxRequestBodyBytes;
});

// Contexto de traza de la solicitud para correlacionar logs de auth, correo y moderación.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITraceContext, HttpContextTraceContext>();

// Capas de la aplicación.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());

// Respeta el esquema original (https) y la IP real cuando la API corre detrás de un proxy.
// Los proxies/CIDR confiables se configuran con ForwardedHeaders__KnownProxies y
// ForwardedHeaders__KnownIPNetworks (separados por coma/punto y coma o indexados).
// En producción sin configuración se conserva un fallback permisivo documentado para Render.
var forwardedHeadersSetup = ForwardedHeadersConfiguration.Read(
    builder.Configuration,
    builder.Environment.IsDevelopment());
builder.Services.Configure<ForwardedHeadersOptions>(forwardedHeadersSetup.ApplyTo);

var authCookieSettings = builder.Configuration
    .GetSection(AuthCookieSettings.SectionName)
    .Get<AuthCookieSettings>() ?? new AuthCookieSettings();
authCookieSettings.Validate();

if (!builder.Environment.IsDevelopment() && !authCookieSettings.Secure)
{
    throw new InvalidOperationException(
        "En producción la cookie de sesión debe usar 'Auth:Cookie:Secure=true'.");
}

builder.Services.Configure<AuthCookieSettings>(builder.Configuration.GetSection(AuthCookieSettings.SectionName));
builder.Services.AddSingleton<AuthCookieWriter>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();

// Swagger/OpenAPI con soporte para probar la API con el JWT de la cookie.
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "UNLaM Study API",
        Version = "v1",
        Description = "API para recursos de estudio, trivias y comunidad de Ingeniería Informática UNLaM."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Copie el valor de la cookie unlam_session y péguelo como Bearer {valor}. El frontend usa la cookie automáticamente."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer", document), new List<string>() }
    });
});

// Autenticación y autorización con JWT.
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            RoleClaimType = JwtTokenGenerator.RoleClaim,
            NameClaimType = JwtTokenGenerator.EmailClaim,
            ClockSkew = TimeSpan.Zero
        };

        // La sesión viaja en una cookie HttpOnly; el header Authorization queda
        // disponible para Swagger y pruebas manuales.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Token) &&
                    context.Request.Cookies.TryGetValue(authCookieSettings.Name, out var cookieToken))
                {
                    context.Token = cookieToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddHostedService<OtpCleanupService>();

// Límite de intentos para los endpoints de autenticación (por IP).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // El frontend lee Retry-After para mostrar la espera; CORS lo expone en la policy.
    options.OnRejected = (context, _) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = Math
                .Ceiling(retryAfter.TotalSeconds)
                .ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
    };

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Aportes colaborativos: 5 apuntes/propuestas por usuario cada 15 minutos.
    // El tope diario compartido se valida en ContributionQuotaService contra la base de datos.
    options.AddPolicy("contributions", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.FindFirst(JwtTokenGenerator.UserIdClaim)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

options.AddPolicy(ExamGradeRateLimiter.PolicyName, ExamGradeRateLimiter.CreatePartition);

    // Solicitudes de amistad: hasta 20 invitaciones por usuario cada 15 minutos.
    options.AddPolicy("friends", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.FindFirst(JwtTokenGenerator.UserIdClaim)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// Health checks: /health (API + base de datos) y /health/live (liveness).
builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

// CORS con credenciales: el origen debe ser exacto y estar configurado en producción.
// Acepta Cors__AllowedOrigins=https://frontend.vercel.app o los índices
// Cors__AllowedOrigins__0, Cors__AllowedOrigins__1, etc.
var allowedOrigins = ReadAllowedOrigins(builder.Configuration);

if (allowedOrigins.Length == 0)
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Configurá 'Cors:AllowedOrigins' con la URL exacta del frontend en producción.");
    }

    allowedOrigins = ["http://localhost:5173", "http://localhost:3000"];
}

if (!builder.Environment.IsDevelopment() &&
    allowedOrigins.Any(origin => !origin.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
{
    throw new InvalidOperationException(
        "En producción, 'Cors:AllowedOrigins' debe usar HTTPS.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy
            .WithOrigins(allowedOrigins)
            .WithHeaders("Content-Type", "Accept", "X-CSRF-Token")
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
            .WithExposedHeaders("Retry-After")
            .AllowCredentials());
});

var app = builder.Build();

app.Logger.LogInformation(
    "Entorno {Environment}. Correo: {EmailProvider}. CORS: {AllowedOrigins}. Migraciones al iniciar: {MigrateOnStartup}.",
    app.Environment.EnvironmentName,
    app.Configuration["Email:Provider"],
    string.Join(", ", allowedOrigins),
    app.Configuration.GetValue<bool>("Database:MigrateOnStartup"));

if (forwardedHeadersSetup.UsedPermissiveFallback)
{
    app.Logger.LogWarning(
        "ForwardedHeaders sin proxies configurados en producción: se mantiene el fallback permisivo " +
        "(confiar en el proxy inmediato) para no romper login/rate limiting en Render. " +
        "Configurá ForwardedHeaders__KnownProxies o ForwardedHeaders__KnownIPNetworks.");
}
else if (forwardedHeadersSetup.ExplicitlyConfigured)
{
    app.Logger.LogInformation(
        "ForwardedHeaders configurado con {KnownProxies} proxy(s) y {KnownIPNetworks} red(es) confiable(s).",
        forwardedHeadersSetup.KnownProxies.Count,
        forwardedHeadersSetup.KnownIPNetworks.Count);
}

// En Render se puede activar la aplicación automática de migraciones con
// Database__MigrateOnStartup=true. En local se recomienda usar dotnet ef.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var migrationScope = app.Services.CreateScope();
    var migrationLogger = migrationScope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("Startup");
    var database = migrationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    await database.Database.MigrateAsync();
    migrationLogger.LogInformation("Migraciones de base de datos aplicadas.");
}

app.UseForwardedHeaders();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "UNLaM Study API v1");
    });
}
else
{
    app.UseHsts();
}

// En producción Render termina TLS y reenvía X-Forwarded-Proto; redirigir dentro del
// contenedor puede romper el health check interno.
if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseMiddleware<CsrfMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = WriteHealthResponse
});

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = WriteHealthResponse
});

// Carga inicial (idempotente) de datos base: materias y usuario moderador.
await SeedDataAsync(app);

app.Run();

static async Task SeedDataAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");

    try
    {
        var subjectService = scope.ServiceProvider.GetRequiredService<ISubjectService>();
        var subjects = await subjectService.SeedAllSubjectsAsync();
        logger.LogInformation("Materias del plan disponibles: {Count}", subjects.Count);

        // Refleja en la base las unidades definidas en FirstYearSubjects (1.º año).
        // Las materias de 2.º a 5.º año se siembran sin unidades y no se sobreescriben al
        // arrancar para preservar las estructuras propuestas y aprobadas por la comunidad.
        await SyncSubjectUnitsAsync(scope.ServiceProvider, logger);

        var prerequisiteCount = await subjectService.SyncPrerequisitesAsync();
        logger.LogInformation("Correlatividades sincronizadas: {Count}", prerequisiteCount);

        var moderatorEmail = app.Configuration["Seed:Moderator:Email"];
        var moderatorPassword = app.Configuration["Seed:Moderator:Password"];

        if (!string.IsNullOrWhiteSpace(moderatorEmail) && !string.IsNullOrWhiteSpace(moderatorPassword))
        {
            var seeder = scope.ServiceProvider.GetRequiredService<IIdentitySeeder>();
            var created = await seeder.EnsureUserAsync(
                moderatorEmail,
                moderatorPassword,
                app.Configuration["Seed:Moderator:FullName"] ?? "Moderador UNLaM",
                UserRole.Moderator);

            if (created)
            {
                logger.LogInformation(
                    "Usuario moderador asegurado: {Email}",
                    LogSanitizer.MaskEmail(moderatorEmail));
            }
        }

        // El contenido de demostración se carga en Development o si se habilita
        // explícitamente con Seed__DemoContent=true (por ejemplo, para una demo en Render).
        var seedDemoContent = app.Configuration.GetValue<bool?>("Seed:DemoContent")
            ?? app.Environment.IsDevelopment();

        if (seedDemoContent)
        {
            await SeedEnglishExamsAsync(scope.ServiceProvider, moderatorEmail, logger);
            await SeedIntroProjectsGuideAsync(scope.ServiceProvider, moderatorEmail, logger);
            await SeedRecentMidtermsGuideAsync(scope.ServiceProvider, moderatorEmail, logger);
            await SeedRecentMidtermsExamsAsync(scope.ServiceProvider, moderatorEmail, logger);
            await SeedAlgebraFirstPartialAsync(scope.ServiceProvider, moderatorEmail, logger);
        }
    }
    catch (Exception ex)
    {
        // No se impide el arranque de la API si la base de datos aún no está disponible.
        logger.LogWarning(ex, "No se pudieron inicializar los datos base.");
    }
}

static async Task SyncSubjectUnitsAsync(IServiceProvider services, ILogger logger)
{
    var subjectRepository = services.GetRequiredService<ISubjectRepository>();
    var resourceRepository = services.GetRequiredService<IResourceRepository>();
    var unitOfWork = services.GetRequiredService<IUnitOfWork>();

    // Comparación liviana contra una foto sin tracking; solo se toca lo que cambió.
    var snapshot = await subjectRepository.GetAllAsync();

    foreach (var definition in FirstYearSubjects.Create())
    {
        var current = snapshot.FirstOrDefault(subject => subject.Code == definition.Code);
        if (current is null || UnitsMatch(current.Units, definition.Units))
        {
            continue;
        }

        var subject = await subjectRepository.GetByIdAsync(current.Id);
        if (subject is null)
        {
            continue;
        }

        var desired = definition.Units.OrderBy(unit => unit.UnitNumber).ToList();
        var renamed = 0;
        var added = 0;
        var removed = 0;

        // 1) Renombrar las unidades cuyo número se conserva.
        foreach (var unit in subject.Units.ToList())
        {
            var target = desired.FirstOrDefault(candidate => candidate.UnitNumber == unit.UnitNumber);
            if (target is not null && target.Title != unit.Title)
            {
                unit.Rename(target.Title);
                renamed++;
            }
        }

        // 2) Agregar las unidades nuevas (marcadas explícitamente para insertarse).
        var currentNumbers = subject.Units.Select(unit => unit.UnitNumber).ToHashSet();
        foreach (var target in desired.Where(candidate => !currentNumbers.Contains(candidate.UnitNumber)))
        {
            var newUnit = subject.AddUnit(target.UnitNumber, target.Title);
            await subjectRepository.AddUnitAsync(newUnit);
            added++;
        }

        // 3) Quitar las unidades que ya no están en el cronograma, salvo que tengan recursos compartidos.
        var desiredNumbers = desired.Select(unit => unit.UnitNumber).ToHashSet();
        foreach (var extra in subject.Units.Where(unit => !desiredNumbers.Contains(unit.UnitNumber)).ToList())
        {
            var resources = await resourceRepository.GetByUnitAsync(extra.Id);
            if (resources.Count > 0)
            {
                logger.LogWarning(
                    "La unidad {Number} de {Subject} quedó fuera del cronograma pero tiene recursos; no se elimina.",
                    extra.UnitNumber,
                    subject.Name);
                continue;
            }

            subject.RemoveUnit(extra);
            await subjectRepository.RemoveUnitAsync(extra);
            removed++;
        }

        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Unidades actualizadas para {Subject}: {Renamed} renombradas, {Added} agregadas, {Removed} eliminadas.",
            subject.Name,
            renamed,
            added,
            removed);
    }

    static bool UnitsMatch(IReadOnlyCollection<Unit> current, IReadOnlyCollection<Unit> desired) =>
        current.Count == desired.Count &&
        current.All(unit =>
        {
            var target = desired.FirstOrDefault(candidate => candidate.UnitNumber == unit.UnitNumber);
            return target is not null && target.Title == unit.Title;
        });
}

static async Task SeedEnglishExamsAsync(IServiceProvider services, string? moderatorEmail, ILogger logger)
{
    if (string.IsNullOrWhiteSpace(moderatorEmail))
    {
        return;
    }

    var subjectRepository = services.GetRequiredService<ISubjectRepository>();
    var subjects = await subjectRepository.GetAllAsync();
    var subject = subjects.FirstOrDefault(s => s.Code == EnglishMidTermExams.SubjectCode);
    if (subject is null)
    {
        return;
    }

    var examService = services.GetRequiredService<IExamService>();
    var existing = await examService.GetApprovedBySubjectAsync(subject.Id);
    if (existing.Count > 0)
    {
        return;
    }

    var userRepository = services.GetRequiredService<IUserRepository>();
    var moderator = await userRepository.GetByEmailAsync(moderatorEmail);
    if (moderator is null)
    {
        return;
    }

    var seeded = 0;
    foreach (var json in EnglishMidTermExams.JsonDocuments)
    {
        await AddApprovedSeedExamAsync(services, subject.Id, moderator.Id, json);
        seeded++;
    }

    logger.LogInformation("Exámenes de ejemplo cargados para {Subject}: {Count}", subject.Name, seeded);
}

static async Task<Exam> AddApprovedSeedExamAsync(
    IServiceProvider services,
    Guid subjectId,
    Guid uploaderId,
    string json)
{
    var imported = ExamJson.Parse(json);
    var title = string.IsNullOrWhiteSpace(imported.Title) ? "Examen sin título" : imported.Title;
    var exam = new Exam(
        Guid.NewGuid(),
        subjectId,
        title,
        imported.Description,
        imported.Type,
        imported.Model,
        uploaderId,
        imported.Document);
    exam.Approve();

    var repository = services.GetRequiredService<IExamRepository>();
    var unitOfWork = services.GetRequiredService<IUnitOfWork>();
    await repository.AddAsync(exam);
    await unitOfWork.SaveChangesAsync();

    return exam;
}

static async Task SeedIntroProjectsGuideAsync(IServiceProvider services, string? moderatorEmail, ILogger logger)
{
    if (string.IsNullOrWhiteSpace(moderatorEmail))
    {
        return;
    }

    var subjectRepository = services.GetRequiredService<ISubjectRepository>();
    var subjects = await subjectRepository.GetAllAsync();
    var subject = subjects.FirstOrDefault(s => s.Code == IntroProjectsGuide.SubjectCode);
    if (subject is null)
    {
        return;
    }

    var guideService = services.GetRequiredService<IStudyGuideService>();
    var existing = await guideService.GetApprovedBySubjectAsync(subject.Id);
    if (existing.Count > 0)
    {
        return;
    }

    var userRepository = services.GetRequiredService<IUserRepository>();
    var moderator = await userRepository.GetByEmailAsync(moderatorEmail);
    if (moderator is null)
    {
        return;
    }

    var guide = await AddApprovedSeedGuideAsync(
        services,
        subject.Id,
        moderator.Id,
        IntroProjectsGuide.JsonDocument);

    logger.LogInformation("Guía de estudio de ejemplo cargada para {Subject}: {Title}", subject.Name, guide.Title);
}

static async Task SeedRecentMidtermsGuideAsync(IServiceProvider services, string? moderatorEmail, ILogger logger)
{
    if (string.IsNullOrWhiteSpace(moderatorEmail))
    {
        return;
    }

    var subjectRepository = services.GetRequiredService<ISubjectRepository>();
    var subjects = await subjectRepository.GetAllAsync();
    var subject = subjects.FirstOrDefault(s => s.Code == RecentMidtermsGuide.SubjectCode);
    if (subject is null)
    {
        return;
    }

    var guideService = services.GetRequiredService<IStudyGuideService>();
    var existing = await guideService.GetApprovedBySubjectAsync(subject.Id);
    if (existing.Any(guide => string.Equals(guide.Title, RecentMidtermsGuide.Title, StringComparison.Ordinal)))
    {
        return;
    }

    var userRepository = services.GetRequiredService<IUserRepository>();
    var moderator = await userRepository.GetByEmailAsync(moderatorEmail);
    if (moderator is null)
    {
        return;
    }

    var guide = await AddApprovedSeedGuideAsync(
        services,
        subject.Id,
        moderator.Id,
        RecentMidtermsGuide.JsonDocument);

    logger.LogInformation("Guía de parciales recientes cargada para {Subject}: {Title}", subject.Name, guide.Title);
}

static async Task<StudyGuide> AddApprovedSeedGuideAsync(
    IServiceProvider services,
    Guid subjectId,
    Guid uploaderId,
    string json)
{
    var imported = GuideJson.Parse(json);
    var title = string.IsNullOrWhiteSpace(imported.Title) ? "Guía sin título" : imported.Title;
    var guide = new StudyGuide(
        Guid.NewGuid(),
        subjectId,
        title,
        imported.Description,
        imported.Document,
        uploaderId);
    guide.Approve();

    var repository = services.GetRequiredService<IStudyGuideRepository>();
    var unitOfWork = services.GetRequiredService<IUnitOfWork>();
    await repository.AddAsync(guide);
    await unitOfWork.SaveChangesAsync();

    return guide;
}

static async Task SeedRecentMidtermsExamsAsync(IServiceProvider services, string? moderatorEmail, ILogger logger)
{
    if (string.IsNullOrWhiteSpace(moderatorEmail))
    {
        return;
    }

    var subjectRepository = services.GetRequiredService<ISubjectRepository>();
    var subjects = await subjectRepository.GetAllAsync();
    var subject = subjects.FirstOrDefault(s => s.Code == RecentMidtermsExams.SubjectCode);
    if (subject is null)
    {
        return;
    }

    var examService = services.GetRequiredService<IExamService>();
    var existing = await examService.GetApprovedBySubjectAsync(subject.Id);

    // Idempotente por título: solo importa los exámenes que todavía no existen.
    var titles = RecentMidtermsExams.Titles;
    var missingIndexes = Enumerable.Range(0, titles.Count)
        .Where(index => existing.All(exam => !string.Equals(exam.Title, titles[index], StringComparison.Ordinal)))
        .ToList();

    if (missingIndexes.Count == 0)
    {
        return;
    }

    var userRepository = services.GetRequiredService<IUserRepository>();
    var moderator = await userRepository.GetByEmailAsync(moderatorEmail);
    if (moderator is null)
    {
        return;
    }

    var documents = RecentMidtermsExams.BuildJsonDocuments();

    foreach (var index in missingIndexes)
    {
        await AddApprovedSeedExamAsync(services, subject.Id, moderator.Id, documents[index]);
    }

    logger.LogInformation(
        "Exámenes de parciales recientes cargados para {Subject}: {Count}",
        subject.Name,
        missingIndexes.Count);
}

static async Task SeedAlgebraFirstPartialAsync(IServiceProvider services, string? moderatorEmail, ILogger logger)
{
    if (string.IsNullOrWhiteSpace(moderatorEmail))
    {
        return;
    }

    var subjectRepository = services.GetRequiredService<ISubjectRepository>();
    var subjects = await subjectRepository.GetAllAsync();
    var subject = subjects.FirstOrDefault(s => s.Code == AlgebraFirstPartial.SubjectCode);
    if (subject is null)
    {
        return;
    }

    var examService = services.GetRequiredService<IExamService>();
    var existing = await examService.GetApprovedBySubjectAsync(subject.Id);
    if (existing.Any(exam => string.Equals(exam.Title, AlgebraFirstPartial.Title, StringComparison.Ordinal)))
    {
        return;
    }

    var userRepository = services.GetRequiredService<IUserRepository>();
    var moderator = await userRepository.GetByEmailAsync(moderatorEmail);
    if (moderator is null)
    {
        return;
    }

    var exam = await AddApprovedSeedExamAsync(
        services,
        subject.Id,
        moderator.Id,
        AlgebraFirstPartial.JsonDocument);

    logger.LogInformation(
        "Práctica de desarrollo de Álgebra cargada para {Subject}: {Title}",
        subject.Name,
        exam.Title);
}

static string[] ReadAllowedOrigins(IConfiguration configuration)
{
    var origins = configuration.GetSection("Cors:AllowedOrigins")
        .GetChildren()
        .Select(child => child.Value)
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Select(value => value!.Trim())
        .ToList();

    // Render también permite cargar una lista separada por comas en una sola variable.
    var singleValue = configuration["Cors:AllowedOrigins"];
    if (!string.IsNullOrWhiteSpace(singleValue))
    {
        origins.AddRange(singleValue.Split(
            [',', ';'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    var normalized = origins
        .Select(origin => origin.TrimEnd('/'))
        .Where(origin => origin.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    foreach (var origin in normalized)
    {
        if (origin == "*" ||
            !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            uri.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException(
                $"'{origin}' no es un origen CORS válido. Usá solo scheme + host (sin ruta, query ni comodines).");
        }
    }

    return normalized;
}

static Task WriteHealthResponse(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";

    var payload = JsonSerializer.Serialize(new
    {
        status = report.Status.ToString(),
        totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
        checks = report.Entries.Select(entry => new
        {
            name = entry.Key,
            status = entry.Value.Status.ToString(),
            durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 1),
            description = entry.Value.Description
        })
    });

    return context.Response.WriteAsync(payload);
}

/// <summary>Necesario para las pruebas de integración.</summary>
public partial class Program;
