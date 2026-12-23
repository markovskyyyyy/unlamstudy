using FluentAssertions;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Tests.Entities;

public class FriendshipTests
{
    [Fact]
    public void Constructor_WithValidParticipants_ShouldCreatePendingFriendshipWithCanonicalPair()
    {
        var id = Guid.NewGuid();
        var userA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var userB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var createdAt = new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

        var friendship = new Friendship(id, userB, userA, createdAt);

        friendship.Id.Should().Be(id);
        friendship.RequesterId.Should().Be(userB);
        friendship.AddresseeId.Should().Be(userA);
        friendship.LowUserId.Should().Be(userA);
        friendship.HighUserId.Should().Be(userB);
        friendship.Status.Should().Be(FriendshipStatus.Pending);
        friendship.IsPending.Should().BeTrue();
        friendship.IsAccepted.Should().BeFalse();
        friendship.CreatedAt.Should().Be(createdAt);
        friendship.RespondedAt.Should().BeNull();
    }

    [Fact]
    public void OrderPair_ShouldBeSymmetric()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Friendship.OrderPair(first, second).Should().Be(Friendship.OrderPair(second, first));
    }

    [Fact]
    public void Constructor_WithSameRequesterAndAddressee_ShouldThrowDomainException()
    {
        var userId = Guid.NewGuid();

        var act = () => new Friendship(Guid.NewGuid(), userId, userId);

        act.Should().Throw<DomainException>().WithMessage("*vos mismo*");
    }

    [Fact]
    public void Constructor_WithEmptyIds_ShouldThrowDomainException()
    {
        var validA = Guid.NewGuid();
        var validB = Guid.NewGuid();

        FluentActions.Invoking(() => new Friendship(Guid.Empty, validA, validB))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => new Friendship(Guid.NewGuid(), Guid.Empty, validB))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => new Friendship(Guid.NewGuid(), validA, Guid.Empty))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void Accept_ByAddressee_ShouldTransitionToAccepted()
    {
        var requesterId = Guid.NewGuid();
        var addresseeId = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId);
        var respondedAt = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);

        friendship.Accept(addresseeId, respondedAt);

        friendship.Status.Should().Be(FriendshipStatus.Accepted);
        friendship.IsAccepted.Should().BeTrue();
        friendship.IsPending.Should().BeFalse();
        friendship.RespondedAt.Should().Be(respondedAt);
    }

    [Fact]
    public void Accept_ByRequesterOrOutsider_ShouldThrowForbiddenException()
    {
        var requesterId = Guid.NewGuid();
        var addresseeId = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId);

        FluentActions.Invoking(() => friendship.Accept(requesterId))
            .Should().Throw<ForbiddenException>();
        FluentActions.Invoking(() => friendship.Accept(Guid.NewGuid()))
            .Should().Throw<ForbiddenException>();
        friendship.IsPending.Should().BeTrue();
    }

    [Fact]
    public void Accept_WhenAlreadyResponded_ShouldThrowConflictException()
    {
        var requesterId = Guid.NewGuid();
        var addresseeId = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId);
        friendship.Accept(addresseeId);

        var act = () => friendship.Accept(addresseeId);

        act.Should().Throw<ConflictException>();
    }

    [Fact]
    public void Reject_ByAddressee_ShouldTransitionToRejected()
    {
        var requesterId = Guid.NewGuid();
        var addresseeId = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId);
        var respondedAt = new DateTime(2026, 12, 21, 11, 0, 0, DateTimeKind.Utc);

        friendship.Reject(addresseeId, respondedAt);

        friendship.Status.Should().Be(FriendshipStatus.Rejected);
        friendship.IsPending.Should().BeFalse();
        friendship.IsAccepted.Should().BeFalse();
        friendship.RespondedAt.Should().Be(respondedAt);
    }

    [Fact]
    public void Reject_ByNonAddressee_ShouldThrowForbiddenException()
    {
        var requesterId = Guid.NewGuid();
        var addresseeId = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId);

        FluentActions.Invoking(() => friendship.Reject(requesterId))
            .Should().Throw<ForbiddenException>();
    }

    [Fact]
    public void Reopen_WhenRejected_ShouldAllowReversingDirectionAndResetPendingState()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), userA, userB);
        friendship.Reject(userB);

        var reopenedAt = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        friendship.Reopen(userB, userA, reopenedAt);

        friendship.Status.Should().Be(FriendshipStatus.Pending);
        friendship.RequesterId.Should().Be(userB);
        friendship.AddresseeId.Should().Be(userA);
        friendship.CreatedAt.Should().Be(reopenedAt);
        friendship.RespondedAt.Should().BeNull();
    }

    [Fact]
    public void Reopen_WhenNotRejected_ShouldThrowConflictException()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), userA, userB);

        FluentActions.Invoking(() => friendship.Reopen(userA, userB))
            .Should().Throw<ConflictException>();
    }

    [Fact]
    public void Reopen_WithDifferentUsers_ShouldThrowDomainException()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), userA, userB);
        friendship.Reject(userB);

        FluentActions.Invoking(() => friendship.Reopen(userA, Guid.NewGuid()))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void GetOtherUserId_ShouldReturnCounterpartOrThrowForOutsider()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), userA, userB);

        friendship.Involves(userA).Should().BeTrue();
        friendship.Involves(userB).Should().BeTrue();
        friendship.Involves(Guid.NewGuid()).Should().BeFalse();
        friendship.GetOtherUserId(userA).Should().Be(userB);
        friendship.GetOtherUserId(userB).Should().Be(userA);

        FluentActions.Invoking(() => friendship.GetOtherUserId(Guid.NewGuid()))
            .Should().Throw<DomainException>();
    }
}
