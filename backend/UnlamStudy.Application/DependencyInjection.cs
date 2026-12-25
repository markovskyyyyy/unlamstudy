using Microsoft.Extensions.DependencyInjection;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Services;

namespace UnlamStudy.Application;

/// <summary>Registro de dependencias de la capa de aplicación.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IContributionQuotaService, ContributionQuotaService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ISubjectService, SubjectService>();
        services.AddScoped<ISubjectVoteService, SubjectVoteService>();
        services.AddScoped<IUnitProposalService, UnitProposalService>();
        services.AddScoped<IResourceService, ResourceService>();
        services.AddScoped<INoteService, NoteService>();
        services.AddScoped<IExamService, ExamService>();
        services.AddScoped<IStudyGuideService, StudyGuideService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IActivityService, ActivityService>();
        services.AddScoped<IDiscoveryService, DiscoveryService>();
        services.AddScoped<IFriendshipService, FriendshipService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IIdentitySeeder, IdentitySeeder>();

        return services;
    }
}
