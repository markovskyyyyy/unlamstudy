using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using UnlamStudy.Api.Controllers;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Friends;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Infrastructure.Security;

namespace UnlamStudy.Api.Tests.Controllers;

public class FriendsControllerTests
{
    private readonly Mock<IFriendshipService> _service = new();

    private FriendsController CreateController(Guid userId)
    {
        var controller = new FriendsController(_service.Object);
        var identity = new ClaimsIdentity(
            new[] { new Claim(JwtTokenGenerator.UserIdClaim, userId.ToString()) },
            "Test");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };

        return controller;
    }

    [Fact]
    public async Task Search_ShouldUseDefaultLimitWhenNotProvidedAndReturnOk()
    {
        var userId = Guid.NewGuid();
        var expected = new[]
        {
            new StudentSearchResultDto(
                Guid.NewGuid(), "Ana Gómez", "an***z@alumno.unlam.edu.ar",
                "Student", 20, FriendRelationshipStatus.None, null)
        };

        _service.Setup(s => s.SearchStudentsAsync(userId, "ana", 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var controller = CreateController(userId);
        var result = await controller.Search("ana", 0, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task SendRequest_ShouldReturn201Created()
    {
        var userId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var created = new FriendRequestDto(
            Guid.NewGuid(), targetId, "Ana Gómez", "an***z@alumno.unlam.edu.ar",
            "Student", 10, "Outgoing", FriendshipStatus.Pending, DateTime.UtcNow);

        _service.Setup(s => s.SendRequestAsync(userId, targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);

        var controller = CreateController(userId);
        var result = await controller.SendRequest(new SendFriendRequestDto(targetId), CancellationToken.None);

        var objectResult = result.Result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status201Created);
        objectResult.Value.Should().Be(created);
    }

    [Fact]
    public async Task AcceptRequest_ShouldReturnOkWithAcceptedDto()
    {
        var userId = Guid.NewGuid();
        var friendshipId = Guid.NewGuid();
        var accepted = new FriendRequestDto(
            friendshipId, Guid.NewGuid(), "Juan Pérez", "ju***z@alumno.unlam.edu.ar",
            "Student", 15, "Incoming", FriendshipStatus.Accepted, DateTime.UtcNow);

        _service.Setup(s => s.AcceptRequestAsync(userId, friendshipId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(accepted);

        var controller = CreateController(userId);
        var result = await controller.AcceptRequest(friendshipId, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().Be(accepted);
    }

    [Fact]
    public async Task RejectCancelAndRemove_ShouldReturnNoContent()
    {
        var userId = Guid.NewGuid();
        var friendshipId = Guid.NewGuid();
        var friendId = Guid.NewGuid();
        var controller = CreateController(userId);

        (await controller.RejectRequest(friendshipId, CancellationToken.None))
            .Should().BeOfType<NoContentResult>();
        (await controller.CancelRequest(friendshipId, CancellationToken.None))
            .Should().BeOfType<NoContentResult>();
        (await controller.RemoveFriend(friendId, CancellationToken.None))
            .Should().BeOfType<NoContentResult>();

        _service.Verify(s => s.RejectRequestAsync(userId, friendshipId, It.IsAny<CancellationToken>()), Times.Once);
        _service.Verify(s => s.CancelRequestAsync(userId, friendshipId, It.IsAny<CancellationToken>()), Times.Once);
        _service.Verify(s => s.RemoveFriendAsync(userId, friendId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetFriendProgress_ShouldReturnOk()
    {
        var userId = Guid.NewGuid();
        var friendId = Guid.NewGuid();
        var progress = new FriendSharedProgressDto(
            Guid.NewGuid(), friendId, "Ana Gómez", "an***z@alumno.unlam.edu.ar",
            "Student", 30, DateTime.UtcNow, 49, 5, 3, 8.5, 2, 4, 2, 8, 85,
            Array.Empty<FriendSubjectBadgeDto>(),
            Array.Empty<FriendApprovedSubjectDto>(),
            Array.Empty<FriendSubjectActivityDto>(),
            new FriendComparisonDto(3, 4, 2, 1, 2, Array.Empty<FriendSubjectBadgeDto>()));

        _service.Setup(s => s.GetFriendProgressAsync(userId, friendId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(progress);

        var controller = CreateController(userId);
        var result = await controller.GetFriendProgress(friendId, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().Be(progress);
    }
}
