using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using UnlamStudy.Api.Controllers;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Discovery;
using UnlamStudy.Infrastructure.Security;

namespace UnlamStudy.Api.Tests.Controllers;

public class SubjectOverviewControllerTests
{
    private readonly Mock<IDiscoveryService> _discoveryService = new();

    private SubjectOverviewController CreateController(Guid? userId = null)
    {
        var controller = new SubjectOverviewController(_discoveryService.Object);
        var identity = userId is null
            ? new ClaimsIdentity()
            : new ClaimsIdentity(
                new[] { new Claim(JwtTokenGenerator.UserIdClaim, userId.Value.ToString()) },
                "Test");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };

        return controller;
    }

    private static SubjectOverviewDto BuildOverview(Guid subjectId, bool isMine) => new(
        subjectId,
        "Programación",
        "PROG1",
        1,
        isMine,
        false,
        null,
        3,
        2,
        1,
        1,
        2,
        Array.Empty<SubjectUnitDto>(),
        Array.Empty<RelatedSubjectDto>(),
        Array.Empty<RelatedSubjectDto>(),
        Array.Empty<ElectiveOptionDto>());

    [Fact]
    public async Task GetOverview_Anonymous_ShouldPassNullUser()
    {
        var subjectId = Guid.NewGuid();
        var overview = BuildOverview(subjectId, false);

        _discoveryService
            .Setup(service => service.GetSubjectOverviewAsync(subjectId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(overview);
        var controller = CreateController();

        var result = await controller.GetOverview(subjectId, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().Be(overview);
    }

    [Fact]
    public async Task GetOverview_Authenticated_ShouldPassUserId()
    {
        var userId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var overview = BuildOverview(subjectId, true);

        _discoveryService
            .Setup(service => service.GetSubjectOverviewAsync(subjectId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(overview);
        var controller = CreateController(userId);

        var result = await controller.GetOverview(subjectId, CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().Be(overview);
        _discoveryService.Verify(
            service => service.GetSubjectOverviewAsync(subjectId, userId, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
