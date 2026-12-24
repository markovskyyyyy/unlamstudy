using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnlamStudy.Api.Extensions;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Friends;

namespace UnlamStudy.Api.Controllers;

[ApiController]
[Route("api/friends")]
[Authorize]
public class FriendsController : ControllerBase
{
    private const int DefaultSearchLimit = 20;

    private readonly IFriendshipService _friendshipService;

    public FriendsController(IFriendshipService friendshipService)
    {
        _friendshipService = friendshipService ?? throw new ArgumentNullException(nameof(friendshipService));
    }

    /// <summary>
    /// Busca compañeros registrados por nombre o correo institucional.
    /// No expone materias ni progreso para resguardar la privacidad.
    /// </summary>
    [HttpGet("search")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentSearchResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<StudentSearchResultDto>>> Search(
        [FromQuery] string? q,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var results = await _friendshipService.SearchStudentsAsync(
            User.GetUserId(),
            q ?? string.Empty,
            limit <= 0 ? DefaultSearchLimit : limit,
            cancellationToken);

        return Ok(results);
    }

    /// <summary>Lista los amigos aceptados del usuario autenticado con sus materias en curso.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FriendSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<FriendSummaryDto>>> GetFriends(
        CancellationToken cancellationToken)
    {
        var friends = await _friendshipService.GetFriendsAsync(User.GetUserId(), cancellationToken);
        return Ok(friends);
    }

    /// <summary>Lista las solicitudes de amistad pendientes (recibidas y enviadas).</summary>
    [HttpGet("requests")]
    [ProducesResponseType(typeof(FriendRequestsOverviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FriendRequestsOverviewDto>> GetRequests(
        CancellationToken cancellationToken)
    {
        var requests = await _friendshipService.GetRequestsAsync(User.GetUserId(), cancellationToken);
        return Ok(requests);
    }

    /// <summary>Envía una solicitud de amistad y genera una notificación para el destinatario.</summary>
    [HttpPost("requests")]
    [EnableRateLimiting("friends")]
    [ProducesResponseType(typeof(FriendRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<FriendRequestDto>> SendRequest(
        [FromBody] SendFriendRequestDto request,
        CancellationToken cancellationToken)
    {
        var created = await _friendshipService.SendRequestAsync(
            User.GetUserId(),
            request.AddresseeId,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Acepta una solicitud de amistad recibida y notifica al remitente.</summary>
    [HttpPatch("requests/{friendshipId:guid}/accept")]
    [ProducesResponseType(typeof(FriendRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FriendRequestDto>> AcceptRequest(
        Guid friendshipId,
        CancellationToken cancellationToken)
    {
        var accepted = await _friendshipService.AcceptRequestAsync(
            User.GetUserId(),
            friendshipId,
            cancellationToken);

        return Ok(accepted);
    }

    /// <summary>Rechaza una solicitud de amistad recibida.</summary>
    [HttpPatch("requests/{friendshipId:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RejectRequest(
        Guid friendshipId,
        CancellationToken cancellationToken)
    {
        await _friendshipService.RejectRequestAsync(
            User.GetUserId(),
            friendshipId,
            cancellationToken);

        return NoContent();
    }

    /// <summary>Cancela una solicitud de amistad enviada que todavía está pendiente.</summary>
    [HttpDelete("requests/{friendshipId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelRequest(
        Guid friendshipId,
        CancellationToken cancellationToken)
    {
        await _friendshipService.CancelRequestAsync(
            User.GetUserId(),
            friendshipId,
            cancellationToken);

        return NoContent();
    }

    /// <summary>Elimina una amistad aceptada. Ambos dejan de ver el progreso compartido.</summary>
    [HttpDelete("{friendUserId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveFriend(
        Guid friendUserId,
        CancellationToken cancellationToken)
    {
        await _friendshipService.RemoveFriendAsync(
            User.GetUserId(),
            friendUserId,
            cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Devuelve las materias en curso, aprobadas y progreso de estudio de un amigo.
    /// Responde 403 Forbidden si los usuarios no son amigos aceptados.
    /// </summary>
    [HttpGet("{friendUserId:guid}/progress")]
    [ProducesResponseType(typeof(FriendSharedProgressDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FriendSharedProgressDto>> GetFriendProgress(
        Guid friendUserId,
        CancellationToken cancellationToken)
    {
        var progress = await _friendshipService.GetFriendProgressAsync(
            User.GetUserId(),
            friendUserId,
            cancellationToken);

        return Ok(progress);
    }
}
