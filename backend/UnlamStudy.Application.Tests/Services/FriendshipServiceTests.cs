using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Dtos.Friends;
using UnlamStudy.Application.Seed;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exams;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Guides;

namespace UnlamStudy.Application.Tests.Services;

public class FriendshipServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IFriendshipRepository> _friendships = new();
    private readonly Mock<INotificationRepository> _notifications = new();
    private readonly Mock<IUserSubjectRepository> _userSubjects = new();
    private readonly Mock<ISubjectRepository> _subjects = new();
    private readonly Mock<IExamRepository> _exams = new();
    private readonly Mock<IStudyGuideRepository> _guides = new();
    private readonly Mock<IExamAttemptRepository> _attempts = new();
    private readonly Mock<IGuideCompletionRepository> _completions = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private FriendshipService CreateSut() => new(
        _users.Object,
        _friendships.Object,
        _notifications.Object,
        _userSubjects.Object,
        _subjects.Object,
        _exams.Object,
        _guides.Object,
        _attempts.Object,
        _completions.Object,
        _unitOfWork.Object,
        TimeProvider.System);

    private static User BuildUser(string localPart, string fullName, int reputation = 0)
    {
        var user = new User(
            Guid.NewGuid(),
            $"{localPart}@alumno.unlam.edu.ar",
            "hashed-password",
            fullName);

        if (reputation > 0)
        {
            user.AddReputationPoints(reputation);
        }

        return user;
    }

    [Fact]
    public async Task SearchStudentsAsync_WithShortQuery_ShouldReturnEmptyWithoutQueryingRepository()
    {
        var sut = CreateSut();

        var result = await sut.SearchStudentsAsync(Guid.NewGuid(), "a");

        result.Should().BeEmpty();
        _users.Verify(
            repo => repo.SearchAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SearchStudentsAsync_ShouldResolveRelationshipStatusesWithoutReadingSubjects()
    {
        var me = BuildUser("yo.student", "Yo Estudiante");
        var friendUser = BuildUser("ana.gomez", "Ana Gómez", 30);
        var outgoingUser = BuildUser("bruno.diaz", "Bruno Díaz", 10);
        var incomingUser = BuildUser("carla.ruiz", "Carla Ruiz", 20);
        var rejectedUser = BuildUser("diego.paz", "Diego Paz", 5);
        var strangerUser = BuildUser("elena.sosa", "Elena Sosa", 0);

        var accepted = new Friendship(Guid.NewGuid(), me.Id, friendUser.Id);
        accepted.Accept(friendUser.Id);

        var outgoing = new Friendship(Guid.NewGuid(), me.Id, outgoingUser.Id);
        var incoming = new Friendship(Guid.NewGuid(), incomingUser.Id, me.Id);

        var rejected = new Friendship(Guid.NewGuid(), me.Id, rejectedUser.Id);
        rejected.Reject(rejectedUser.Id);

        _users
            .Setup(repo => repo.SearchAsync("a", me.Id, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<User>());
        _users
            .Setup(repo => repo.SearchAsync("an", me.Id, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { friendUser, outgoingUser, incomingUser, rejectedUser, strangerUser });

        _friendships
            .Setup(repo => repo.GetForUserAsync(me.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { accepted, outgoing, incoming, rejected });

        var sut = CreateSut();
        var results = await sut.SearchStudentsAsync(me.Id, "  an  ");

        results.Should().HaveCount(5);
        results.Should().ContainSingle(item =>
            item.UserId == friendUser.Id &&
            item.RelationshipStatus == FriendRelationshipStatus.Friends &&
            item.FriendshipId == accepted.Id &&
            item.EmailHint == "an***z@alumno.unlam.edu.ar");
        results.Should().ContainSingle(item =>
            item.UserId == outgoingUser.Id &&
            item.RelationshipStatus == FriendRelationshipStatus.OutgoingPending &&
            item.FriendshipId == outgoing.Id);
        results.Should().ContainSingle(item =>
            item.UserId == incomingUser.Id &&
            item.RelationshipStatus == FriendRelationshipStatus.IncomingPending &&
            item.FriendshipId == incoming.Id);
        results.Should().ContainSingle(item =>
            item.UserId == rejectedUser.Id &&
            item.RelationshipStatus == FriendRelationshipStatus.None &&
            item.FriendshipId == null);
        results.Should().ContainSingle(item =>
            item.UserId == strangerUser.Id &&
            item.RelationshipStatus == FriendRelationshipStatus.None &&
            item.FriendshipId == null);

        _userSubjects.Verify(
            repo => repo.GetByUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SendRequestAsync_ShouldCreateFriendshipAndNotificationForAddressee()
    {
        var requester = BuildUser("juan.perez", "Juan Pérez");
        var addressee = BuildUser("ana.gomez", "Ana Gómez");

        _users.Setup(repo => repo.GetByIdAsync(requester.Id, It.IsAny<CancellationToken>())).ReturnsAsync(requester);
        _users.Setup(repo => repo.GetByIdAsync(addressee.Id, It.IsAny<CancellationToken>())).ReturnsAsync(addressee);
        _friendships.Setup(repo => repo.GetBetweenAsync(requester.Id, addressee.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Friendship?)null);

        Friendship? savedFriendship = null;
        _friendships
            .Setup(repo => repo.AddAsync(It.IsAny<Friendship>(), It.IsAny<CancellationToken>()))
            .Callback<Friendship, CancellationToken>((item, _) => savedFriendship = item)
            .Returns(Task.CompletedTask);

        Notification? savedNotification = null;
        _notifications
            .Setup(repo => repo.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((item, _) => savedNotification = item)
            .Returns(Task.CompletedTask);

        var sut = CreateSut();
        var result = await sut.SendRequestAsync(requester.Id, addressee.Id);

        result.UserId.Should().Be(addressee.Id);
        result.Direction.Should().Be("Outgoing");
        result.Status.Should().Be(FriendshipStatus.Pending);

        savedFriendship.Should().NotBeNull();
        savedFriendship!.RequesterId.Should().Be(requester.Id);
        savedFriendship.AddresseeId.Should().Be(addressee.Id);

        savedNotification.Should().NotBeNull();
        savedNotification!.UserId.Should().Be(addressee.Id);
        savedNotification.ActorUserId.Should().Be(requester.Id);
        savedNotification.Type.Should().Be(NotificationType.FriendRequestReceived);
        savedNotification.ReferenceId.Should().Be(savedFriendship.Id);
        savedNotification.Message.Should().Contain("Juan Pérez");

        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SendRequestAsync_ToSelf_ShouldThrowDomainException()
    {
        var userId = Guid.NewGuid();
        var sut = CreateSut();

        var act = () => sut.SendRequestAsync(userId, userId);

        await act.Should().ThrowAsync<DomainException>();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SendRequestAsync_WhenAlreadyFriendsOrPending_ShouldThrowConflictException()
    {
        var requester = BuildUser("juan.perez", "Juan Pérez");
        var addressee = BuildUser("ana.gomez", "Ana Gómez");

        _users.Setup(repo => repo.GetByIdAsync(requester.Id, It.IsAny<CancellationToken>())).ReturnsAsync(requester);
        _users.Setup(repo => repo.GetByIdAsync(addressee.Id, It.IsAny<CancellationToken>())).ReturnsAsync(addressee);

        var reversePending = new Friendship(Guid.NewGuid(), addressee.Id, requester.Id);
        _friendships.Setup(repo => repo.GetBetweenAsync(requester.Id, addressee.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(reversePending);

        var sut = CreateSut();
        await FluentActions.Invoking(() => sut.SendRequestAsync(requester.Id, addressee.Id))
            .Should().ThrowAsync<ConflictException>().WithMessage("*ya te envió una solicitud*");

        reversePending.Accept(requester.Id);
        await FluentActions.Invoking(() => sut.SendRequestAsync(requester.Id, addressee.Id))
            .Should().ThrowAsync<ConflictException>().WithMessage("*Ya sos amigo*");
    }

    [Fact]
    public async Task SendRequestAsync_WhenPreviouslyRejected_ShouldReopenAndNotify()
    {
        var requester = BuildUser("juan.perez", "Juan Pérez");
        var addressee = BuildUser("ana.gomez", "Ana Gómez");
        var rejected = new Friendship(Guid.NewGuid(), addressee.Id, requester.Id);
        rejected.Reject(requester.Id);

        _users.Setup(repo => repo.GetByIdAsync(requester.Id, It.IsAny<CancellationToken>())).ReturnsAsync(requester);
        _users.Setup(repo => repo.GetByIdAsync(addressee.Id, It.IsAny<CancellationToken>())).ReturnsAsync(addressee);
        _friendships.Setup(repo => repo.GetBetweenAsync(requester.Id, addressee.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rejected);

        var sut = CreateSut();
        var result = await sut.SendRequestAsync(requester.Id, addressee.Id);

        result.FriendshipId.Should().Be(rejected.Id);
        rejected.Status.Should().Be(FriendshipStatus.Pending);
        rejected.RequesterId.Should().Be(requester.Id);
        rejected.AddresseeId.Should().Be(addressee.Id);
        _friendships.Verify(repo => repo.Update(rejected), Times.Once);
        _notifications.Verify(
            repo => repo.AddAsync(
                It.Is<Notification>(item =>
                    item.UserId == addressee.Id &&
                    item.Type == NotificationType.FriendRequestReceived &&
                    item.ReferenceId == rejected.Id),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task AcceptRequestAsync_ShouldAcceptMarkInviteReadAndNotifyRequester()
    {
        var requester = BuildUser("juan.perez", "Juan Pérez");
        var addressee = BuildUser("ana.gomez", "Ana Gómez");
        var friendship = new Friendship(Guid.NewGuid(), requester.Id, addressee.Id);
        var inviteNotification = new Notification(
            Guid.NewGuid(),
            addressee.Id,
            NotificationType.FriendRequestReceived,
            "Nueva solicitud de amistad",
            "Juan Pérez te envió una solicitud.",
            requester.Id,
            friendship.Id);

        _friendships.Setup(repo => repo.GetByIdAsync(friendship.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(friendship);
        _notifications.Setup(repo => repo.GetByReferenceAsync(
                friendship.Id, NotificationType.FriendRequestReceived, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { inviteNotification });
        _users.Setup(repo => repo.GetByIdAsync(addressee.Id, It.IsAny<CancellationToken>())).ReturnsAsync(addressee);
        _users.Setup(repo => repo.GetByIdAsync(requester.Id, It.IsAny<CancellationToken>())).ReturnsAsync(requester);

        var sut = CreateSut();
        var result = await sut.AcceptRequestAsync(addressee.Id, friendship.Id);

        result.Status.Should().Be(FriendshipStatus.Accepted);
        friendship.IsAccepted.Should().BeTrue();
        inviteNotification.IsRead.Should().BeTrue();

        _notifications.Verify(
            repo => repo.AddAsync(
                It.Is<Notification>(item =>
                    item.UserId == requester.Id &&
                    item.ActorUserId == addressee.Id &&
                    item.Type == NotificationType.FriendRequestAccepted &&
                    item.ReferenceId == friendship.Id),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelRequestAsync_ByRequester_ShouldDeleteFriendshipAndItsNotifications()
    {
        var requesterId = Guid.NewGuid();
        var addresseeId = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId);
        var notification = new Notification(
            Guid.NewGuid(),
            addresseeId,
            NotificationType.FriendRequestReceived,
            "Nueva solicitud",
            "Mensaje",
            requesterId,
            friendship.Id);

        _friendships.Setup(repo => repo.GetByIdAsync(friendship.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(friendship);
        _notifications.Setup(repo => repo.GetByReferenceAsync(
                friendship.Id, NotificationType.FriendRequestReceived, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { notification });

        var sut = CreateSut();
        await sut.CancelRequestAsync(requesterId, friendship.Id);

        _notifications.Verify(repo => repo.RemoveRange(It.Is<IEnumerable<Notification>>(list => list.Contains(notification))), Times.Once);
        _friendships.Verify(repo => repo.Remove(friendship), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelRequestAsync_ByAddressee_ShouldThrowForbiddenException()
    {
        var requesterId = Guid.NewGuid();
        var addresseeId = Guid.NewGuid();
        var friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId);

        _friendships.Setup(repo => repo.GetByIdAsync(friendship.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(friendship);

        var sut = CreateSut();
        await FluentActions.Invoking(() => sut.CancelRequestAsync(addresseeId, friendship.Id))
            .Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task GetFriendProgressAsync_WhenNotAcceptedFriends_ShouldThrowForbiddenException()
    {
        var meId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var pending = new Friendship(Guid.NewGuid(), meId, otherId);
        var rejected = new Friendship(Guid.NewGuid(), meId, otherId);
        rejected.Reject(otherId);

        var sut = CreateSut();

        _friendships.Setup(repo => repo.GetBetweenAsync(meId, otherId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Friendship?)null);
        await FluentActions.Invoking(() => sut.GetFriendProgressAsync(meId, otherId))
            .Should().ThrowAsync<ForbiddenException>();

        _friendships.Setup(repo => repo.GetBetweenAsync(meId, otherId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(pending);
        await FluentActions.Invoking(() => sut.GetFriendProgressAsync(meId, otherId))
            .Should().ThrowAsync<ForbiddenException>();

        _friendships.Setup(repo => repo.GetBetweenAsync(meId, otherId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rejected);
        await FluentActions.Invoking(() => sut.GetFriendProgressAsync(meId, otherId))
            .Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task GetFriendProgressAsync_ForAcceptedFriend_ShouldReturnSharedSubjectsGradesAndActivity()
    {
        var me = BuildUser("yo.student", "Yo Estudiante");
        var friend = BuildUser("ana.gomez", "Ana Gómez", 40);
        var friendship = new Friendship(Guid.NewGuid(), me.Id, friend.Id);
        friendship.Accept(friend.Id);

        var sharedCurrent = new Subject(Guid.NewGuid(), "Álgebra y Geometría Analítica I", "03627", 1);
        var friendOnlyCurrent = new Subject(Guid.NewGuid(), "Física I", "03628", 1);
        var approvedGraded = new Subject(Guid.NewGuid(), "Matemática Discreta", "03621", 1);
        var approvedNoGrade = new Subject(Guid.NewGuid(), "Inglés Nivel I", "00901", 1);

        var myCurrentUs = new UserSubject(Guid.NewGuid(), me.Id, sharedCurrent.Id);
        var myApprovedUs = new UserSubject(Guid.NewGuid(), me.Id, approvedGraded.Id);
        myApprovedUs.MarkApproved(9);

        var friendSharedUs = new UserSubject(Guid.NewGuid(), friend.Id, sharedCurrent.Id);
        var friendOnlyUs = new UserSubject(Guid.NewGuid(), friend.Id, friendOnlyCurrent.Id);
        var friendApprovedGradedUs = new UserSubject(Guid.NewGuid(), friend.Id, approvedGraded.Id);
        friendApprovedGradedUs.MarkApproved(8);
        var friendApprovedNoGradeUs = new UserSubject(Guid.NewGuid(), friend.Id, approvedNoGrade.Id);
        friendApprovedNoGradeUs.MarkApproved(null);

        var importedExam = ExamJson.Parse(EnglishMidTermExams.JsonDocuments[0]);
        var exam = new Exam(
            Guid.NewGuid(),
            approvedNoGrade.Id,
            importedExam.Title,
            importedExam.Description,
            importedExam.Type,
            importedExam.Model,
            friend.Id,
            importedExam.Document);
        exam.Approve();

        var importedGuide = GuideJson.Parse(IntroProjectsGuide.JsonDocument);
        var guide = new StudyGuide(
            Guid.NewGuid(),
            sharedCurrent.Id,
            importedGuide.Title,
            importedGuide.Description,
            importedGuide.Document,
            friend.Id);
        guide.Approve();

        var attempt = new ExamAttempt(Guid.NewGuid(), friend.Id, exam.Id, 9, 10, 90, 9);
        var completion = new GuideCompletion(Guid.NewGuid(), friend.Id, guide.Id, 8, 10);

        _friendships.Setup(repo => repo.GetBetweenAsync(me.Id, friend.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(friendship);
        _users.Setup(repo => repo.GetByIdAsync(friend.Id, It.IsAny<CancellationToken>())).ReturnsAsync(friend);
        _subjects.Setup(repo => repo.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { sharedCurrent, friendOnlyCurrent, approvedGraded, approvedNoGrade });
        _userSubjects.Setup(repo => repo.GetByUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                myCurrentUs,
                myApprovedUs,
                friendSharedUs,
                friendOnlyUs,
                friendApprovedGradedUs,
                friendApprovedNoGradeUs
            });
        _attempts.Setup(repo => repo.GetByUserAsync(friend.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { attempt });
        _completions.Setup(repo => repo.GetByUserAsync(friend.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { completion });
        _attempts.Setup(repo => repo.GetByUserAsync(me.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ExamAttempt>());
        _completions.Setup(repo => repo.GetByUserAsync(me.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<GuideCompletion>());
        _exams.Setup(repo => repo.GetByStatusAsync(ExamStatus.Approved, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { exam });
        _guides.Setup(repo => repo.GetByStatusAsync(GuideStatus.Approved, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { guide });

        var sut = CreateSut();
        var progress = await sut.GetFriendProgressAsync(me.Id, friend.Id);

        progress.UserId.Should().Be(friend.Id);
        progress.TotalCurriculumSubjects.Should().Be(4);
        progress.CurrentSubjectsCount.Should().Be(2);
        progress.CommonCurrentSubjectsCount.Should().Be(1);
        progress.ApprovedSubjectsCount.Should().Be(2);
        progress.AverageSubjectGrade.Should().Be(8);
        progress.ExamAttempts.Should().Be(1);
        progress.GuidesCompleted.Should().Be(1);
        progress.AverageExamGrade.Should().Be(9);
        progress.AverageGuidePercentage.Should().Be(80);
        progress.CurrentSubjects.First().SubjectId.Should().Be(sharedCurrent.Id);
        progress.CurrentSubjects.First().IsSharedWithMe.Should().BeTrue();
        progress.Comparison.SharedCurrentSubjects.Should().ContainSingle(item => item.SubjectId == sharedCurrent.Id);
        progress.Comparison.SharedApprovedSubjectsCount.Should().Be(1);
        progress.SubjectActivity.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("ana.gomez@alumno.unlam.edu.ar", "an***z@alumno.unlam.edu.ar")]
    [InlineData("ab@alumno.unlam.edu.ar", "a***@alumno.unlam.edu.ar")]
    [InlineData("juan@alumno.unlam.edu.ar", "j***n@alumno.unlam.edu.ar")]
    public void MaskEmail_ShouldPreservePrivacy(string email, string expected)
    {
        FriendshipService.MaskEmail(email).Should().Be(expected);
    }
}
