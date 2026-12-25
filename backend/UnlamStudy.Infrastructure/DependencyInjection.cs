using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Security;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Settings;
using UnlamStudy.Infrastructure.Email;
using UnlamStudy.Infrastructure.Persistence;
using UnlamStudy.Infrastructure.Persistence.Repositories;
using UnlamStudy.Infrastructure.Security;

namespace UnlamStudy.Infrastructure;

/// <summary>Registro de dependencias de la capa de infraestructura.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment = true)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Configurá 'ConnectionStrings:DefaultConnection' (o la variable ConnectionStrings__DefaultConnection).");
        }

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString));

        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
            ?? new JwtSettings();

        if (string.IsNullOrWhiteSpace(jwtSettings.Key) || jwtSettings.Key.Length < 32)
        {
            throw new InvalidOperationException(
                "Falta configurar 'Jwt:Key' con al menos 32 caracteres. En desarrollo usá " +
                "'dotnet user-secrets set \"Jwt:Key\" \"<valor-aleatorio>\" --project UnlamStudy.Api'; " +
                "en producción, la variable de entorno 'Jwt__Key'.");
        }

        if (string.IsNullOrWhiteSpace(jwtSettings.Issuer) || string.IsNullOrWhiteSpace(jwtSettings.Audience))
        {
            throw new InvalidOperationException(
                "Las opciones 'Jwt:Issuer' y 'Jwt:Audience' son obligatorias.");
        }

        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));

        var otpSettings = configuration.GetSection(OtpSettings.SectionName).Get<OtpSettings>()
            ?? new OtpSettings();
        otpSettings.Validate();

        if (string.Equals(jwtSettings.Key, otpSettings.HmacKey, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "'Jwt:Key' y 'Otp:HmacKey' deben ser claves distintas.");
        }

        services.AddSingleton(otpSettings);

        var emailSettings = configuration.GetSection(EmailSettings.SectionName).Get<EmailSettings>()
            ?? new EmailSettings();
        emailSettings.Validate(isDevelopment);
        services.AddSingleton(emailSettings);

        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISubjectRepository, SubjectRepository>();
        services.AddScoped<ISubjectPrerequisiteRepository, SubjectPrerequisiteRepository>();
        services.AddScoped<IResourceRepository, ResourceRepository>();
        services.AddScoped<INoteEditProposalRepository, NoteEditProposalRepository>();
        services.AddScoped<IUnitProposalRepository, UnitProposalRepository>();
        services.AddScoped<IExamRepository, ExamRepository>();
        services.AddScoped<IStudyGuideRepository, StudyGuideRepository>();
        services.AddScoped<IUserSubjectRepository, UserSubjectRepository>();
        services.AddScoped<ISubjectVoteRepository, SubjectVoteRepository>();
        services.AddScoped<IExamAttemptRepository, ExamAttemptRepository>();
        services.AddScoped<IGuideCompletionRepository, GuideCompletionRepository>();
        services.AddScoped<IContributionQuotaRepository, ContributionQuotaRepository>();
        services.AddScoped<IAuthChallengeRepository, AuthChallengeRepository>();
        services.AddScoped<IFriendshipRepository, FriendshipRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();

        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddSingleton<ISecureTokenGenerator, SecureTokenGenerator>();

        if (string.Equals(emailSettings.Provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, LoggingEmailSender>();
        }

        return services;
    }
}
