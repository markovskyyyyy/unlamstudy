using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnlamStudy.Api.Configuration;
using UnlamStudy.Api.Extensions;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Guides;
using UnlamStudy.Application.Dtos.Me;
using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Api.Controllers;

[ApiController]
[Route("api/guides")]
public class StudyGuidesController : ControllerBase
{
    private readonly IStudyGuideService _guideService;
    private readonly IActivityService _activityService;

    public StudyGuidesController(IStudyGuideService guideService, IActivityService activityService)
    {
        _guideService = guideService ?? throw new ArgumentNullException(nameof(guideService));
        _activityService = activityService ?? throw new ArgumentNullException(nameof(activityService));
    }

    /// <summary>
    /// Importa una guía de estudio desde su JSON. Toda guía queda pendiente hasta que
    /// otro moderador o administrador la apruebe.
    /// </summary>
    [HttpPost]
    [Authorize]
    [EnableRateLimiting("contributions")]
    [RequestSizeLimit(RequestSizeLimits.ExamOrGuideImport)]
    [ProducesResponseType(typeof(StudyGuideSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<StudyGuideSummaryDto>> Import(
        [FromBody] CreateStudyGuideDto request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var guide = await _guideService.ImportAsync(request, userId, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = guide.Id }, guide);
    }

    /// <summary>Reemplaza el contenido de una guía a partir de su JSON editado (solo Moderator/Admin).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Moderator,Admin")]
    [RequestSizeLimit(RequestSizeLimits.ExamOrGuideImport)]
    [ProducesResponseType(typeof(StudyGuideSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudyGuideSummaryDto>> Update(
        Guid id,
        [FromBody] UpdateStudyGuideDto request,
        CancellationToken cancellationToken)
    {
        var guide = await _guideService.UpdateAsync(id, request, cancellationToken);
        return Ok(guide);
    }

    /// <summary>Lista las guías aprobadas de una materia.</summary>
    [HttpGet("subject/{subjectId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<StudyGuideSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudyGuideSummaryDto>>> GetBySubject(
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        var guides = await _guideService.GetApprovedBySubjectAsync(subjectId, cancellationToken);
        return Ok(guides);
    }

    /// <summary>
    /// Devuelve el detalle de una guía para estudiarla.
    /// Las guías que no están aprobadas solo son visibles para Moderator/Admin.
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(StudyGuideDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudyGuideDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var guide = await _guideService.GetByIdAsync(id, cancellationToken);

        if (guide.Status != GuideStatus.Approved && !User.IsModeratorOrAdmin())
        {
            return NotFound();
        }

        return Ok(guide);
    }

    /// <summary>Devuelve el JSON canónico de la guía para editarla (solo Moderator/Admin).</summary>
    [HttpGet("{id:guid}/source")]
    [Authorize(Roles = "Moderator,Admin")]
    [ProducesResponseType(typeof(StudyGuideSourceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudyGuideSourceDto>> GetSource(Guid id, CancellationToken cancellationToken)
    {
        var source = await _guideService.GetSourceAsync(id, cancellationToken);
        return Ok(source);
    }

    /// <summary>Corrige una respuesta puntual y devuelve la respuesta correcta con su explicación.</summary>
    [HttpPost("{id:guid}/check")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GuideCheckResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GuideCheckResultDto>> Check(
        Guid id,
        [FromBody] CheckGuideAnswerDto request,
        CancellationToken cancellationToken)
    {
        var guide = await _guideService.GetByIdAsync(id, cancellationToken);

        if (guide.Status != GuideStatus.Approved && !User.IsModeratorOrAdmin())
        {
            return NotFound();
        }

        var result = await _guideService.CheckAnswerAsync(id, request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Guarda una guía completada con el resultado obtenido por el alumno.
    /// </summary>
    [HttpPost("{id:guid}/completions")]
    [Authorize]
    [ProducesResponseType(typeof(GuideCompletionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GuideCompletionResultDto>> RecordCompletion(
        Guid id,
        [FromBody] RecordGuideCompletionDto request,
        CancellationToken cancellationToken)
    {
        var result = await _activityService.RecordGuideCompletionAsync(
            User.GetUserId(),
            id,
            request,
            cancellationToken);

        return Ok(result);
    }
}
