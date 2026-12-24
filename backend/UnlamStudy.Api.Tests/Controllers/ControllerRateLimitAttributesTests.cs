using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnlamStudy.Api.Configuration;
using UnlamStudy.Api.Controllers;

namespace UnlamStudy.Api.Tests.Controllers;

public class ControllerRateLimitAttributesTests
{
    public static IEnumerable<object[]> ContributionEndpoints => new[]
    {
        new object[] { typeof(ResourcesController), nameof(ResourcesController.Create) },
        new object[] { typeof(ResourcesController), nameof(ResourcesController.CreateNote) },
        new object[] { typeof(ResourcesController), nameof(ResourcesController.CreateProposal) },
        new object[] { typeof(ExamsController), nameof(ExamsController.Import) },
        new object[] { typeof(StudyGuidesController), nameof(StudyGuidesController.Import) },
        new object[] { typeof(SubjectsController), nameof(SubjectsController.CreateUnitProposal) }
    };

    public static IEnumerable<object[]> RequestSizeEndpoints => new[]
    {
        new object[] { typeof(ResourcesController), nameof(ResourcesController.Create), RequestSizeLimits.ResourceCreate },
        new object[] { typeof(ResourcesController), nameof(ResourcesController.CreateNote), RequestSizeLimits.NoteContent },
        new object[] { typeof(ResourcesController), nameof(ResourcesController.CreateProposal), RequestSizeLimits.NoteContent },
        new object[] { typeof(ExamsController), nameof(ExamsController.Import), RequestSizeLimits.ExamOrGuideImport },
        new object[] { typeof(ExamsController), nameof(ExamsController.Grade), RequestSizeLimits.ExamAnswers },
        new object[] { typeof(ExamsController), nameof(ExamsController.RecordAttempt), RequestSizeLimits.ExamAnswers },
        new object[] { typeof(StudyGuidesController), nameof(StudyGuidesController.Import), RequestSizeLimits.ExamOrGuideImport },
        new object[] { typeof(StudyGuidesController), nameof(StudyGuidesController.Update), RequestSizeLimits.ExamOrGuideImport },
        new object[] { typeof(SubjectsController), nameof(SubjectsController.CreateUnitProposal), RequestSizeLimits.UnitProposal }
    };

    [Theory]
    [MemberData(nameof(ContributionEndpoints))]
    public void ContributionEndpoint_ShouldUseContributionsRateLimitPolicy(Type controllerType, string methodName)
    {
        var attribute = GetMethodAttribute<EnableRateLimitingAttribute>(controllerType, methodName);

        attribute.PolicyName.Should().Be("contributions");
    }

    [Fact]
    public void GradeEndpoint_ShouldUseExamGradeRateLimitPolicy()
    {
        var attribute = GetMethodAttribute<EnableRateLimitingAttribute>(
            typeof(ExamsController),
            nameof(ExamsController.Grade));

        attribute.PolicyName.Should().Be(ExamGradeRateLimiter.PolicyName);
    }

    [Theory]
    [MemberData(nameof(RequestSizeEndpoints))]
    public void MutatingEndpoint_ShouldDeclareExpectedRequestSizeLimit(
        Type controllerType,
        string methodName,
        long expectedMaxBytes)
    {
        var attribute = GetMethodAttribute<RequestSizeLimitAttribute>(controllerType, methodName);
        var byteField = attribute.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(long));

        byteField.GetValue(attribute).Should().Be(expectedMaxBytes);
    }

    private static T GetMethodAttribute<T>(Type controllerType, string methodName)
        where T : Attribute
    {
        var method = controllerType.GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        method.Should().NotBeNull($"method {controllerType.Name}.{methodName} should exist");

        var attribute = method!.GetCustomAttribute<T>();
        attribute.Should().NotBeNull($"{controllerType.Name}.{methodName} should declare {typeof(T).Name}");

        return attribute!;
    }
}
