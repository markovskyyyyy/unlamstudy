using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using UnlamStudy.Api.Controllers;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Subjects;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Infrastructure.Security;

namespace UnlamStudy.Api.Tests.Controllers;

public class SubjectVotesControllerTests
{
    private readonly Mock<ISubjectVoteService> _voteService = new();

    private SubjectVotesController CreateController(Guid? userId = null)
    {
        var controller = new SubjectVotesController(_voteService.Object);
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

    private static SubjectVotesDto BuildEmptyVotes(Guid subjectId) =>
        new(
            subjectId,
            "03627",
            IsElectiveSlot: false,
            Summary: new VoteSummaryDto(
                0,
                null,
                null,
                Array.Empty<DifficultyCountDto>(),
                Array.Empty<ModalityCountDto>(),
                null),
            Electives: Array.Empty<ElectiveVoteSummaryDto>());

    [Fact]
    public void Actions_ShouldEnforceExpectedAuthorizationAttributes()
    {
        typeof(SubjectVotesController).GetMethod(nameof(SubjectVotesController.GetVotes))!
            .GetCustomAttributes(typeof(AllowAnonymousAttribute), false)
            .Should().NotBeEmpty();

        typeof(SubjectVotesController).GetMethod(nameof(SubjectVotesController.UpsertVote))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Should().NotBeEmpty();

        typeof(SubjectVotesController).GetMethod(nameof(SubjectVotesController.DeleteVote))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetVotes_Anonymous_ShouldPassNullUser()
    {
        var subjectId = Guid.NewGuid();
        var dto = BuildEmptyVotes(subjectId);
        _voteService.Setup(service => service.GetBySubjectAsync(subjectId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var controller = CreateController();
        var result = await controller.GetVotes(subjectId, CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(dto);
    }

    [Fact]
    public async Task UpsertVote_Authenticated_ShouldForwardUserIdAndRequest()
    {
        var userId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var request = new UpsertSubjectVoteRequestDto(4, RecommendedModality.Cuatrimestre, null);
        var dto = BuildEmptyVotes(subjectId);

        _voteService.Setup(service => service.UpsertVoteAsync(userId, subjectId, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var controller = CreateController(userId);
        var result = await controller.UpsertVote(subjectId, request, CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(dto);
        _voteService.Verify(
            service => service.UpsertVoteAsync(userId, subjectId, request, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteVote_Authenticated_ShouldForwardElectiveKey()
    {
        var userId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var dto = BuildEmptyVotes(subjectId);

        _voteService.Setup(service => service.DeleteVoteAsync(userId, subjectId, "vision-artificial", It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var controller = CreateController(userId);
        var result = await controller.DeleteVote(subjectId, "vision-artificial", CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(dto);
        _voteService.Verify(
            service => service.DeleteVoteAsync(userId, subjectId, "vision-artificial", It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
