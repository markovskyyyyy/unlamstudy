using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using UnlamStudy.Api.Controllers;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Notifications;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Infrastructure.Security;

namespace UnlamStudy.Api.Tests.Controllers;

public class NotificationsControllerTests
{
    private readonly Mock<INotificationService> _service = new();

    private NotificationsController CreateController(Guid userId)
    {
        var controller = new NotificationsController(_service.Object);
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
    public async Task GetSummary_ShouldReturnOk()
    {
        var userId = Guid.NewGuid();
        var summary = new NotificationSummaryDto(4, 2);
        _service.Setup(s => s.GetSummaryAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);

        var controller = CreateController(userId);
        var result = await controller.GetSummary(CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().Be(summary);
    }

    [Fact]
    public async Task GetNotifications_ShouldUseDefaultTakeAndReturnOk()
    {
        var userId = Guid.NewGuid();
        var items = new[]
        {
            new NotificationDto(
                Guid.NewGuid(),
                NotificationType.FriendRequestReceived,
                Guid.NewGuid(),
                "Ana Gómez",
                Guid.NewGuid(),
                "Nueva solicitud",
                "Ana Gómez te envió una solicitud.",
                false,
                null,
                DateTime.UtcNow,
                FriendshipStatus.Pending)
        };

        _service.Setup(s => s.GetNotificationsAsync(userId, 30, It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

        var controller = CreateController(userId);
        var result = await controller.GetNotifications(0, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(items);
    }

    [Fact]
    public async Task MarkAsReadAndMarkAllAsRead_ShouldReturnNoContent()
    {
        var userId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        var controller = CreateController(userId);

        (await controller.MarkAsRead(notificationId, CancellationToken.None))
            .Should().BeOfType<NoContentResult>();
        (await controller.MarkAllAsRead(CancellationToken.None))
            .Should().BeOfType<NoContentResult>();

        _service.Verify(s => s.MarkAsReadAsync(userId, notificationId, It.IsAny<CancellationToken>()), Times.Once);
        _service.Verify(s => s.MarkAllAsReadAsync(userId, It.IsAny<CancellationToken>()), Times.Once);
    }
}
