using FluentAssertions;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Tests.Entities;

public class NotificationTests
{
    [Fact]
    public void Constructor_WithValidData_ShouldCreateUnreadNotification()
    {
        var id = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var referenceId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);

        var notification = new Notification(
            id,
            userId,
            NotificationType.FriendRequestReceived,
            "  Nueva solicitud de amistad  ",
            "  Ana Gómez te envió una solicitud de amistad.  ",
            actorId,
            referenceId,
            createdAt);

        notification.Id.Should().Be(id);
        notification.UserId.Should().Be(userId);
        notification.ActorUserId.Should().Be(actorId);
        notification.ReferenceId.Should().Be(referenceId);
        notification.Type.Should().Be(NotificationType.FriendRequestReceived);
        notification.Title.Should().Be("Nueva solicitud de amistad");
        notification.Message.Should().Be("Ana Gómez te envió una solicitud de amistad.");
        notification.IsRead.Should().BeFalse();
        notification.ReadAt.Should().BeNull();
        notification.CreatedAt.Should().Be(createdAt);
    }

    [Fact]
    public void Constructor_WithInvalidArguments_ShouldThrowDomainException()
    {
        var validUser = Guid.NewGuid();

        FluentActions.Invoking(() => new Notification(
            Guid.Empty, validUser, NotificationType.FriendRequestReceived, "Título", "Mensaje"))
            .Should().Throw<DomainException>();

        FluentActions.Invoking(() => new Notification(
            Guid.NewGuid(), Guid.Empty, NotificationType.FriendRequestReceived, "Título", "Mensaje"))
            .Should().Throw<DomainException>();

        FluentActions.Invoking(() => new Notification(
            Guid.NewGuid(), validUser, NotificationType.FriendRequestReceived, "   ", "Mensaje"))
            .Should().Throw<DomainException>();

        FluentActions.Invoking(() => new Notification(
            Guid.NewGuid(), validUser, NotificationType.FriendRequestReceived,
            new string('a', Notification.MaxTitleLength + 1), "Mensaje"))
            .Should().Throw<DomainException>();

        FluentActions.Invoking(() => new Notification(
            Guid.NewGuid(), validUser, NotificationType.FriendRequestReceived, "Título", "   "))
            .Should().Throw<DomainException>();

        FluentActions.Invoking(() => new Notification(
            Guid.NewGuid(), validUser, NotificationType.FriendRequestReceived,
            "Título", new string('b', Notification.MaxMessageLength + 1)))
            .Should().Throw<DomainException>();

        FluentActions.Invoking(() => new Notification(
            Guid.NewGuid(), validUser, NotificationType.FriendRequestReceived,
            "Título", "Mensaje", actorUserId: Guid.Empty))
            .Should().Throw<DomainException>();

        FluentActions.Invoking(() => new Notification(
            Guid.NewGuid(), validUser, NotificationType.FriendRequestReceived,
            "Título", "Mensaje", referenceId: Guid.Empty))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkAsRead_ShouldSetReadTimestampIdempotently()
    {
        var notification = new Notification(
            Guid.NewGuid(),
            Guid.NewGuid(),
            NotificationType.FriendRequestAccepted,
            "Solicitud aceptada",
            "Juan aceptó tu solicitud.");
        var firstReadAt = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
        var laterReadAt = new DateTime(2026, 12, 23, 14, 0, 0, DateTimeKind.Utc);

        notification.MarkAsRead(firstReadAt);
        notification.MarkAsRead(laterReadAt);

        notification.IsRead.Should().BeTrue();
        notification.ReadAt.Should().Be(firstReadAt);
    }
}
