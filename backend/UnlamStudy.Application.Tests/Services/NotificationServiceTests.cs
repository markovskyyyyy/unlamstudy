using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class NotificationServiceTests
{
    private readonly Mock<INotificationRepository> _notifications = new();
    private readonly Mock<IFriendshipRepository> _friendships = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private NotificationService CreateSut() => new(
        _notifications.Object,
        _friendships.Object,
        _users.Object,
        _unitOfWork.Object,
        TimeProvider.System);

    [Fact]
    public async Task GetSummaryAsync_ShouldReturnUnreadAndPendingFriendRequestCounts()
    {
        var userId = Guid.NewGuid();
        _notifications.Setup(repo => repo.CountUnreadAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);
        _friendships.Setup(repo => repo.CountPendingIncomingAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        var sut = CreateSut();
        var summary = await sut.GetSummaryAsync(userId);

        summary.UnreadCount.Should().Be(3);
        summary.PendingFriendRequestsCount.Should().Be(2);
    }

    [Fact]
    public async Task GetNotificationsAsync_ShouldEnrichActorNameAndFriendRequestStatus()
    {
        var userId = Guid.NewGuid();
        var actor = new User(Guid.NewGuid(), "ana@alumno.unlam.edu.ar", "hash", "Ana Gómez");
        var friendship = new Friendship(Guid.NewGuid(), actor.Id, userId);

        var notification = new Notification(
            Guid.NewGuid(),
            userId,
            NotificationType.FriendRequestReceived,
            "Nueva solicitud de amistad",
            "Ana Gómez te envió una solicitud de amistad.",
            actor.Id,
            friendship.Id);

        _notifications.Setup(repo => repo.GetByUserAsync(userId, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { notification });
        _users.Setup(repo => repo.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { actor });
        _friendships.Setup(repo => repo.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { friendship });

        var sut = CreateSut();
        var items = await sut.GetNotificationsAsync(userId, 20);

        items.Should().ContainSingle();
        items[0].ActorFullName.Should().Be("Ana Gómez");
        items[0].FriendRequestStatus.Should().Be(FriendshipStatus.Pending);
        items[0].IsRead.Should().BeFalse();
    }

    [Fact]
    public async Task MarkAsReadAsync_ForOwnNotification_ShouldMarkAndSave()
    {
        var userId = Guid.NewGuid();
        var notification = new Notification(
            Guid.NewGuid(),
            userId,
            NotificationType.FriendRequestAccepted,
            "Solicitud aceptada",
            "Aceptada.");

        _notifications.Setup(repo => repo.GetByIdAsync(notification.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);

        var sut = CreateSut();
        await sut.MarkAsReadAsync(userId, notification.Id);

        notification.IsRead.Should().BeTrue();
        _notifications.Verify(repo => repo.Update(notification), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MarkAsReadAsync_ForAnotherUsersNotification_ShouldThrowForbiddenException()
    {
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var notification = new Notification(
            Guid.NewGuid(),
            ownerId,
            NotificationType.FriendRequestReceived,
            "Nueva solicitud",
            "Mensaje");

        _notifications.Setup(repo => repo.GetByIdAsync(notification.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);

        var sut = CreateSut();
        await FluentActions.Invoking(() => sut.MarkAsReadAsync(otherUserId, notification.Id))
            .Should().ThrowAsync<ForbiddenException>();
        notification.IsRead.Should().BeFalse();
    }

    [Fact]
    public async Task MarkAllAsReadAsync_ShouldUpdateAllUnreadNotifications()
    {
        var userId = Guid.NewGuid();
        var first = new Notification(Guid.NewGuid(), userId, NotificationType.FriendRequestReceived, "T1", "M1");
        var second = new Notification(Guid.NewGuid(), userId, NotificationType.FriendRequestAccepted, "T2", "M2");

        _notifications.Setup(repo => repo.GetUnreadByUserAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { first, second });

        var sut = CreateSut();
        await sut.MarkAllAsReadAsync(userId);

        first.IsRead.Should().BeTrue();
        second.IsRead.Should().BeTrue();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
