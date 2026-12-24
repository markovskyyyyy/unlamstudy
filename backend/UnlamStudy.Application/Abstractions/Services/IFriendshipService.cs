using UnlamStudy.Application.Dtos.Friends;

namespace UnlamStudy.Application.Abstractions.Services;

/// <summary>
/// Gestión de compañeros, solicitudes de amistad y vista de progreso compartido
/// restringida exclusivamente a amigos aceptados.
/// </summary>
public interface IFriendshipService
{
    Task<IReadOnlyList<StudentSearchResultDto>> SearchStudentsAsync(
        Guid currentUserId,
        string query,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<FriendRequestDto> SendRequestAsync(
        Guid requesterId,
        Guid addresseeId,
        CancellationToken cancellationToken = default);

    Task<FriendRequestsOverviewDto> GetRequestsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<FriendRequestDto> AcceptRequestAsync(
        Guid currentUserId,
        Guid friendshipId,
        CancellationToken cancellationToken = default);

    Task RejectRequestAsync(
        Guid currentUserId,
        Guid friendshipId,
        CancellationToken cancellationToken = default);

    Task CancelRequestAsync(
        Guid currentUserId,
        Guid friendshipId,
        CancellationToken cancellationToken = default);

    Task RemoveFriendAsync(
        Guid currentUserId,
        Guid friendUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FriendSummaryDto>> GetFriendsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<FriendSharedProgressDto> GetFriendProgressAsync(
        Guid currentUserId,
        Guid friendUserId,
        CancellationToken cancellationToken = default);
}
