using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnlamStudy.Api.Extensions;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Subjects;

namespace UnlamStudy.Api.Controllers;

[ApiController]
[Route("api/subjects/{subjectId:guid}/votes")]
public class SubjectVotesController : ControllerBase
{
    private readonly ISubjectVoteService _voteService;

    public SubjectVotesController(ISubjectVoteService voteService)
    {
        _voteService = voteService ?? throw new ArgumentNullException(nameof(voteService));
    }

    /// <summary>
    /// Devuelve los agregados anónimos de dificultad y modalidad recomendada para la materia.
    /// En espacios de electivas (03672, 03673, 03674), desglosa los resultados por cada electiva.
    /// Si hay sesión iniciada, incluye únicamente el voto propio (<c>myVote</c>).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SubjectVotesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubjectVotesDto>> GetVotes(
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        var votes = await _voteService.GetBySubjectAsync(
            subjectId,
            User.GetUserIdOrNull(),
            cancellationToken);

        return Ok(votes);
    }

    /// <summary>
    /// Crea o actualiza el voto anónimo del usuario autenticado (@alumno.unlam.edu.ar).
    /// En espacios de electivas se requiere <c>electiveKey</c> para diferenciar cada materia electiva.
    /// </summary>
    [HttpPut]
    [Authorize]
    [ProducesResponseType(typeof(SubjectVotesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubjectVotesDto>> UpsertVote(
        Guid subjectId,
        [FromBody] UpsertSubjectVoteRequestDto request,
        CancellationToken cancellationToken)
    {
        var votes = await _voteService.UpsertVoteAsync(
            User.GetUserId(),
            subjectId,
            request,
            cancellationToken);

        return Ok(votes);
    }

    /// <summary>Elimina el voto del usuario autenticado para la materia o electiva indicada.</summary>
    [HttpDelete]
    [Authorize]
    [ProducesResponseType(typeof(SubjectVotesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubjectVotesDto>> DeleteVote(
        Guid subjectId,
        [FromQuery] string? electiveKey,
        CancellationToken cancellationToken)
    {
        var votes = await _voteService.DeleteVoteAsync(
            User.GetUserId(),
            subjectId,
            electiveKey,
            cancellationToken);

        return Ok(votes);
    }
}
