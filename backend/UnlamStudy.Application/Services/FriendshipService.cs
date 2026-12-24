using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Friends;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IFriendshipService" />
public class FriendshipService : IFriendshipService
{
    private const int MinSearchLength = 2;

    private readonly IUserRepository _userRepository;
    private readonly IFriendshipRepository _friendshipRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly IUserSubjectRepository _userSubjectRepository;
    private readonly ISubjectRepository _subjectRepository;
    private readonly IExamRepository _examRepository;
    private readonly IStudyGuideRepository _guideRepository;
    private readonly IExamAttemptRepository _attemptRepository;
    private readonly IGuideCompletionRepository _completionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public FriendshipService(
        IUserRepository userRepository,
        IFriendshipRepository friendshipRepository,
        INotificationRepository notificationRepository,
        IUserSubjectRepository userSubjectRepository,
        ISubjectRepository subjectRepository,
        IExamRepository examRepository,
        IStudyGuideRepository guideRepository,
        IExamAttemptRepository attemptRepository,
        IGuideCompletionRepository completionRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _friendshipRepository = friendshipRepository ?? throw new ArgumentNullException(nameof(friendshipRepository));
        _notificationRepository = notificationRepository ?? throw new ArgumentNullException(nameof(notificationRepository));
        _userSubjectRepository = userSubjectRepository ?? throw new ArgumentNullException(nameof(userSubjectRepository));
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _examRepository = examRepository ?? throw new ArgumentNullException(nameof(examRepository));
        _guideRepository = guideRepository ?? throw new ArgumentNullException(nameof(guideRepository));
        _attemptRepository = attemptRepository ?? throw new ArgumentNullException(nameof(attemptRepository));
        _completionRepository = completionRepository ?? throw new ArgumentNullException(nameof(completionRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<IReadOnlyList<StudentSearchResultDto>> SearchStudentsAsync(
        Guid currentUserId,
        string query,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var term = (query ?? string.Empty).Trim();
        if (term.Length < MinSearchLength)
        {
            return Array.Empty<StudentSearchResultDto>();
        }

        var clampedLimit = Math.Clamp(limit, 1, 30);
        var users = await _userRepository.SearchAsync(term, currentUserId, clampedLimit, cancellationToken);
        if (users.Count == 0)
        {
            return Array.Empty<StudentSearchResultDto>();
        }

        var friendships = await _friendshipRepository.GetForUserAsync(currentUserId, cancellationToken);
        var byOtherUser = friendships.ToDictionary(friendship => friendship.GetOtherUserId(currentUserId));

        return users
            .Select(user =>
            {
                var (status, friendshipId) = ResolveRelationship(
                    currentUserId,
                    byOtherUser.GetValueOrDefault(user.Id));

                return new StudentSearchResultDto(
                    user.Id,
                    user.FullName,
                    MaskEmail(user.Email),
                    user.Role.ToString(),
                    user.ReputationPoints,
                    status,
                    friendshipId);
            })
            .ToList();
    }

    public async Task<FriendRequestDto> SendRequestAsync(
        Guid requesterId,
        Guid addresseeId,
        CancellationToken cancellationToken = default)
    {
        if (addresseeId == Guid.Empty)
        {
            throw new DomainException("El estudiante destinatario es obligatorio.");
        }

        if (requesterId == addresseeId)
        {
            throw new DomainException("No podés enviarte una solicitud de amistad a vos mismo.");
        }

        var requester = await _userRepository.GetByIdAsync(requesterId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el usuario autenticado.");

        var addressee = await _userRepository.GetByIdAsync(addresseeId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el estudiante seleccionado.");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var existing = await _friendshipRepository.GetBetweenAsync(requesterId, addresseeId, cancellationToken);
        Friendship friendship;

        if (existing is not null)
        {
            if (existing.IsAccepted)
            {
                throw new ConflictException("Ya sos amigo de este estudiante.");
            }

            if (existing.IsPending)
            {
                if (existing.RequesterId == requesterId)
                {
                    throw new ConflictException("Ya enviaste una solicitud de amistad pendiente a este estudiante.");
                }

                throw new ConflictException(
                    "Este estudiante ya te envió una solicitud de amistad. Podés aceptarla desde tus solicitudes pendientes.");
            }

            existing.Reopen(requesterId, addresseeId, now);
            _friendshipRepository.Update(existing);
            friendship = existing;
        }
        else
        {
            friendship = new Friendship(Guid.NewGuid(), requesterId, addresseeId, now);
            await _friendshipRepository.AddAsync(friendship, cancellationToken);
        }

        var notification = new Notification(
            Guid.NewGuid(),
            addresseeId,
            NotificationType.FriendRequestReceived,
            "Nueva solicitud de amistad",
            $"{requester.FullName} te envió una solicitud de amistad.",
            actorUserId: requesterId,
            referenceId: friendship.Id,
            createdAt: now);

        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapRequest(friendship, addressee, "Outgoing");
    }

    public async Task<FriendRequestsOverviewDto> GetRequestsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var pending = await _friendshipRepository.GetPendingForUserAsync(currentUserId, cancellationToken);
        if (pending.Count == 0)
        {
            return new FriendRequestsOverviewDto(
                Array.Empty<FriendRequestDto>(),
                Array.Empty<FriendRequestDto>());
        }

        var otherUserIds = pending
            .Select(friendship => friendship.GetOtherUserId(currentUserId))
            .Distinct()
            .ToList();

        var users = await _userRepository.GetByIdsAsync(otherUserIds, cancellationToken);
        var userById = users.ToDictionary(user => user.Id);

        var incoming = new List<FriendRequestDto>();
        var outgoing = new List<FriendRequestDto>();

        foreach (var friendship in pending.OrderByDescending(item => item.CreatedAt))
        {
            var otherId = friendship.GetOtherUserId(currentUserId);
            if (!userById.TryGetValue(otherId, out var otherUser))
            {
                continue;
            }

            if (friendship.AddresseeId == currentUserId)
            {
                incoming.Add(MapRequest(friendship, otherUser, "Incoming"));
            }
            else
            {
                outgoing.Add(MapRequest(friendship, otherUser, "Outgoing"));
            }
        }

        return new FriendRequestsOverviewDto(incoming, outgoing);
    }

    public async Task<FriendRequestDto> AcceptRequestAsync(
        Guid currentUserId,
        Guid friendshipId,
        CancellationToken cancellationToken = default)
    {
        var friendship = await _friendshipRepository.GetByIdAsync(friendshipId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró la solicitud de amistad.");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        friendship.Accept(currentUserId, now);
        _friendshipRepository.Update(friendship);

        await MarkRequestNotificationsReadAsync(friendship.Id, currentUserId, now, cancellationToken);

        var accepter = await _userRepository.GetByIdAsync(currentUserId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el usuario autenticado.");
        var requester = await _userRepository.GetByIdAsync(friendship.RequesterId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el estudiante que envió la solicitud.");

        var acceptedNotification = new Notification(
            Guid.NewGuid(),
            friendship.RequesterId,
            NotificationType.FriendRequestAccepted,
            "Solicitud de amistad aceptada",
            $"{accepter.FullName} aceptó tu solicitud de amistad. Ya pueden ver su progreso compartido.",
            actorUserId: currentUserId,
            referenceId: friendship.Id,
            createdAt: now);

        await _notificationRepository.AddAsync(acceptedNotification, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapRequest(friendship, requester, "Incoming");
    }

    public async Task RejectRequestAsync(
        Guid currentUserId,
        Guid friendshipId,
        CancellationToken cancellationToken = default)
    {
        var friendship = await _friendshipRepository.GetByIdAsync(friendshipId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró la solicitud de amistad.");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        friendship.Reject(currentUserId, now);
        _friendshipRepository.Update(friendship);

        await MarkRequestNotificationsReadAsync(friendship.Id, currentUserId, now, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task CancelRequestAsync(
        Guid currentUserId,
        Guid friendshipId,
        CancellationToken cancellationToken = default)
    {
        var friendship = await _friendshipRepository.GetByIdAsync(friendshipId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró la solicitud de amistad.");

        if (friendship.RequesterId != currentUserId)
        {
            throw new ForbiddenException("Solo quien envió la solicitud puede cancelarla.");
        }

        if (!friendship.IsPending)
        {
            throw new ConflictException("Solo se pueden cancelar solicitudes pendientes.");
        }

        var notifications = await _notificationRepository.GetByReferenceAsync(
            friendship.Id,
            NotificationType.FriendRequestReceived,
            cancellationToken);

        if (notifications.Count > 0)
        {
            _notificationRepository.RemoveRange(notifications);
        }

        _friendshipRepository.Remove(friendship);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveFriendAsync(
        Guid currentUserId,
        Guid friendUserId,
        CancellationToken cancellationToken = default)
    {
        if (friendUserId == Guid.Empty)
        {
            throw new DomainException("El Id del amigo es obligatorio.");
        }

        var friendship = await _friendshipRepository.GetBetweenAsync(currentUserId, friendUserId, cancellationToken);
        if (friendship is null || !friendship.IsAccepted)
        {
            throw new KeyNotFoundException("No se encontró una amistad activa con ese estudiante.");
        }

        _friendshipRepository.Remove(friendship);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FriendSummaryDto>> GetFriendsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var friendships = await _friendshipRepository.GetAcceptedForUserAsync(currentUserId, cancellationToken);
        if (friendships.Count == 0)
        {
            return Array.Empty<FriendSummaryDto>();
        }

        var friendIds = friendships
            .Select(friendship => friendship.GetOtherUserId(currentUserId))
            .Distinct()
            .ToList();

        var users = await _userRepository.GetByIdsAsync(friendIds, cancellationToken);
        var userById = users.ToDictionary(user => user.Id);

        var subjects = await _subjectRepository.GetAllAsync(cancellationToken);
        var subjectById = subjects.ToDictionary(subject => subject.Id);

        var allUserIds = friendIds.Append(currentUserId).Distinct().ToList();
        var userSubjects = await _userSubjectRepository.GetByUsersAsync(allUserIds, cancellationToken);
        var subjectsByUser = userSubjects
            .GroupBy(item => item.UserId)
            .ToDictionary(group => group.Key, group => group.ToList());

        var myCurrentSubjectIds = subjectsByUser.GetValueOrDefault(currentUserId, [])
            .Where(item => !item.IsApproved)
            .Select(item => item.SubjectId)
            .ToHashSet();

        var result = new List<FriendSummaryDto>(friendships.Count);

        foreach (var friendship in friendships)
        {
            var friendId = friendship.GetOtherUserId(currentUserId);
            if (!userById.TryGetValue(friendId, out var friend))
            {
                continue;
            }

            var friendUserSubjects = subjectsByUser.GetValueOrDefault(friendId, []);
            var currentSubjects = friendUserSubjects
                .Where(item => !item.IsApproved && subjectById.ContainsKey(item.SubjectId))
                .Select(item =>
                {
                    var subject = subjectById[item.SubjectId];
                    return new FriendSubjectBadgeDto(
                        subject.Id,
                        subject.Name,
                        subject.Code,
                        subject.Year,
                        myCurrentSubjectIds.Contains(subject.Id));
                })
                .OrderByDescending(item => item.IsSharedWithMe)
                .ThenBy(item => item.Year)
                .ThenBy(item => item.Name)
                .ToList();

            var approvedCount = friendUserSubjects
                .Count(item => item.IsApproved && subjectById.ContainsKey(item.SubjectId));

            var commonCurrentCount = currentSubjects.Count(item => item.IsSharedWithMe);

            result.Add(new FriendSummaryDto(
                friendship.Id,
                friend.Id,
                friend.FullName,
                MaskEmail(friend.Email),
                friend.Role.ToString(),
                friend.ReputationPoints,
                friendship.RespondedAt ?? friendship.CreatedAt,
                currentSubjects.Count,
                approvedCount,
                commonCurrentCount,
                currentSubjects));
        }

        return result
            .OrderByDescending(item => item.CommonCurrentSubjectsCount)
            .ThenByDescending(item => item.CurrentSubjectsCount)
            .ThenBy(item => item.FullName)
            .ToList();
    }

    public async Task<FriendSharedProgressDto> GetFriendProgressAsync(
        Guid currentUserId,
        Guid friendUserId,
        CancellationToken cancellationToken = default)
    {
        if (friendUserId == Guid.Empty)
        {
            throw new DomainException("El Id del amigo es obligatorio.");
        }

        if (currentUserId == friendUserId)
        {
            throw new DomainException("Podés consultar tu propio progreso desde tu perfil.");
        }

        var friendship = await _friendshipRepository.GetBetweenAsync(currentUserId, friendUserId, cancellationToken);
        if (friendship is null || !friendship.IsAccepted)
        {
            throw new ForbiddenException(
                "Solo podés ver las materias en curso y el progreso compartido de amigos aceptados.");
        }

        var friend = await _userRepository.GetByIdAsync(friendUserId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el estudiante seleccionado.");

        var subjects = await _subjectRepository.GetAllAsync(cancellationToken);
        var subjectById = subjects.ToDictionary(subject => subject.Id);

        var pairSubjects = await _userSubjectRepository.GetByUsersAsync(
            [currentUserId, friendUserId],
            cancellationToken);

        var mySubjects = pairSubjects.Where(item => item.UserId == currentUserId).ToList();
        var friendSubjects = pairSubjects.Where(item => item.UserId == friendUserId).ToList();

        var myCurrentIds = mySubjects
            .Where(item => !item.IsApproved && subjectById.ContainsKey(item.SubjectId))
            .Select(item => item.SubjectId)
            .ToHashSet();

        var myApprovedIds = mySubjects
            .Where(item => item.IsApproved && subjectById.ContainsKey(item.SubjectId))
            .Select(item => item.SubjectId)
            .ToHashSet();

        var currentSubjects = friendSubjects
            .Where(item => !item.IsApproved && subjectById.ContainsKey(item.SubjectId))
            .Select(item =>
            {
                var subject = subjectById[item.SubjectId];
                return new FriendSubjectBadgeDto(
                    subject.Id,
                    subject.Name,
                    subject.Code,
                    subject.Year,
                    myCurrentIds.Contains(subject.Id));
            })
            .OrderByDescending(item => item.IsSharedWithMe)
            .ThenBy(item => item.Year)
            .ThenBy(item => item.Name)
            .ToList();

        var approvedSubjects = friendSubjects
            .Where(item => item.IsApproved && subjectById.ContainsKey(item.SubjectId))
            .Select(item =>
            {
                var subject = subjectById[item.SubjectId];
                return new FriendApprovedSubjectDto(
                    subject.Id,
                    subject.Name,
                    subject.Code,
                    subject.Year,
                    item.Grade,
                    item.ApprovedAt!.Value,
                    myApprovedIds.Contains(subject.Id));
            })
            .OrderBy(item => item.Year)
            .ThenBy(item => item.Name)
            .ToList();

        var grades = approvedSubjects
            .Where(item => item.Grade.HasValue)
            .Select(item => item.Grade!.Value)
            .ToList();

        var averageSubjectGrade = grades.Count == 0
            ? (double?)null
            : Math.Round(grades.Average(), 2);

        var friendAttempts = await _attemptRepository.GetByUserAsync(friendUserId, cancellationToken);
        var friendCompletions = await _completionRepository.GetByUserAsync(friendUserId, cancellationToken);
        var myAttempts = await _attemptRepository.GetByUserAsync(currentUserId, cancellationToken);
        var myCompletions = await _completionRepository.GetByUserAsync(currentUserId, cancellationToken);

        var approvedExams = await _examRepository.GetByStatusAsync(ExamStatus.Approved, cancellationToken);
        var examById = approvedExams.ToDictionary(exam => exam.Id);
        var approvedGuides = await _guideRepository.GetByStatusAsync(GuideStatus.Approved, cancellationToken);
        var guideById = approvedGuides.ToDictionary(guide => guide.Id);

        var subjectActivity = BuildSubjectActivity(
            friendAttempts,
            friendCompletions,
            examById,
            guideById,
            subjectById);

        var sharedCurrentSubjects = currentSubjects
            .Where(item => item.IsSharedWithMe)
            .ToList();

        var sharedApprovedCount = approvedSubjects.Count(item => item.IsApprovedByMe);

        var averageExamGrade = friendAttempts.Count == 0
            ? 0
            : (int)Math.Round(friendAttempts.Average(attempt => attempt.Grade), MidpointRounding.AwayFromZero);

        var averageGuidePercentage = friendCompletions.Count == 0
            ? 0
            : (int)Math.Round(
                friendCompletions.Average(completion => completion.Percentage),
                MidpointRounding.AwayFromZero);

        var comparison = new FriendComparisonDto(
            myCurrentIds.Count,
            myApprovedIds.Count,
            myAttempts.Count,
            myCompletions.Count,
            sharedApprovedCount,
            sharedCurrentSubjects);

        return new FriendSharedProgressDto(
            friendship.Id,
            friend.Id,
            friend.FullName,
            MaskEmail(friend.Email),
            friend.Role.ToString(),
            friend.ReputationPoints,
            friendship.RespondedAt ?? friendship.CreatedAt,
            subjects.Count,
            approvedSubjects.Count,
            currentSubjects.Count,
            averageSubjectGrade,
            sharedCurrentSubjects.Count,
            friendAttempts.Count,
            friendCompletions.Count,
            averageExamGrade,
            averageGuidePercentage,
            currentSubjects,
            approvedSubjects,
            subjectActivity,
            comparison);
    }

    public static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return string.Empty;
        }

        var atIndex = email.IndexOf('@');
        if (atIndex <= 0)
        {
            return "***";
        }

        var local = email[..atIndex];
        var domain = email[(atIndex + 1)..];

        if (local.Length <= 2)
        {
            return $"{local[0]}***@{domain}";
        }

        if (local.Length <= 4)
        {
            return $"{local[0]}***{local[^1]}@{domain}";
        }

        return $"{local[..2]}***{local[^1]}@{domain}";
    }

    private async Task MarkRequestNotificationsReadAsync(
        Guid friendshipId,
        Guid userId,
        DateTime readAt,
        CancellationToken cancellationToken)
    {
        var notifications = await _notificationRepository.GetByReferenceAsync(
            friendshipId,
            NotificationType.FriendRequestReceived,
            cancellationToken);

        foreach (var notification in notifications.Where(item => item.UserId == userId && !item.IsRead))
        {
            notification.MarkAsRead(readAt);
            _notificationRepository.Update(notification);
        }
    }

    private static (FriendRelationshipStatus Status, Guid? FriendshipId) ResolveRelationship(
        Guid currentUserId,
        Friendship? friendship)
    {
        if (friendship is null || friendship.Status == FriendshipStatus.Rejected)
        {
            return (FriendRelationshipStatus.None, null);
        }

        if (friendship.IsAccepted)
        {
            return (FriendRelationshipStatus.Friends, friendship.Id);
        }

        return friendship.RequesterId == currentUserId
            ? (FriendRelationshipStatus.OutgoingPending, friendship.Id)
            : (FriendRelationshipStatus.IncomingPending, friendship.Id);
    }

    private static FriendRequestDto MapRequest(Friendship friendship, User otherUser, string direction) =>
        new(
            friendship.Id,
            otherUser.Id,
            otherUser.FullName,
            MaskEmail(otherUser.Email),
            otherUser.Role.ToString(),
            otherUser.ReputationPoints,
            direction,
            friendship.Status,
            friendship.CreatedAt);

    private static IReadOnlyList<FriendSubjectActivityDto> BuildSubjectActivity(
        IReadOnlyList<ExamAttempt> attempts,
        IReadOnlyList<GuideCompletion> completions,
        IReadOnlyDictionary<Guid, Exam> examById,
        IReadOnlyDictionary<Guid, StudyGuide> guideById,
        IReadOnlyDictionary<Guid, Subject> subjectById)
    {
        var progress = new Dictionary<Guid, (int Guides, int Exams, List<int> Grades)>();

        foreach (var completion in completions)
        {
            if (!guideById.TryGetValue(completion.StudyGuideId, out var guide))
            {
                continue;
            }

            var current = progress.GetValueOrDefault(guide.SubjectId);
            progress[guide.SubjectId] = (current.Guides + 1, current.Exams, current.Grades ?? new List<int>());
        }

        foreach (var attempt in attempts)
        {
            if (!examById.TryGetValue(attempt.ExamId, out var exam))
            {
                continue;
            }

            var current = progress.GetValueOrDefault(exam.SubjectId);
            var grades = current.Grades ?? new List<int>();
            grades.Add(attempt.Grade);
            progress[exam.SubjectId] = (current.Guides, current.Exams + 1, grades);
        }

        return progress
            .Select(entry =>
            {
                var subject = subjectById.GetValueOrDefault(entry.Key);
                var grades = entry.Value.Grades ?? new List<int>();

                return new FriendSubjectActivityDto(
                    entry.Key,
                    subject?.Name ?? "Sin materia",
                    subject?.Code ?? string.Empty,
                    entry.Value.Guides,
                    entry.Value.Exams,
                    grades.Count == 0 ? 0 : (int)Math.Round(grades.Average(), MidpointRounding.AwayFromZero));
            })
            .OrderBy(item => item.SubjectName)
            .ToList();
    }
}
