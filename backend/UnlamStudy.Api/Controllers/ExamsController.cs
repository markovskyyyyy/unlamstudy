using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnlamStudy.Api.Configuration;
using UnlamStudy.Api.Extensions;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Exams;
using UnlamStudy.Application.Dtos.Me;
using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Api.Controllers;

[ApiController]
[Route("api/exams")]
public class ExamsController : ControllerBase
{
    private readonly IExamService _examService;
    private readonly IActivityService _activityService;

    public ExamsController(IExamService examService, IActivityService activityService)
    {
        _examService = examService ?? throw new ArgumentNullException(nameof(examService));
        _activityService = activityService ?? throw new ArgumentNullException(nameof(activityService));
    }

    /// <summary>Importa un examen desde su JSON (queda en estado Pending hasta su moderación).</summary>
    [HttpPost]
    [Authorize]
    [EnableRateLimiting("contributions")]
    [RequestSizeLimit(RequestSizeLimits.ExamOrGuideImport)]
    [ProducesResponseType(typeof(ExamSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ExamSummaryDto>> Import(
        [FromBody] CreateExamDto request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var exam = await _examService.ImportAsync(request, userId, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = exam.Id }, exam);
    }

    /// <summary>Lista los exámenes aprobados de una materia.</summary>
    [HttpGet("subject/{subjectId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ExamSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExamSummaryDto>>> GetBySubject(
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        var exams = await _examService.GetApprovedBySubjectAsync(subjectId, cancellationToken);
        return Ok(exams);
    }

    /// <summary>Devuelve el detalle de un examen aprobado para rendirlo.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ExamDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var exam = await _examService.GetByIdAsync(id, cancellationToken);

        if (exam.Status != ExamStatus.Approved)
        {
            return NotFound();
        }

        return Ok(exam);
    }

    /// <summary>Corrige un conjunto de respuestas y devuelve la nota (escala del examen).</summary>
    [HttpPost("grade")]
    [AllowAnonymous]
    [EnableRateLimiting(ExamGradeRateLimiter.PolicyName)]
    [RequestSizeLimit(RequestSizeLimits.ExamAnswers)]
    [ProducesResponseType(typeof(ExamGradeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ExamGradeResponseDto>> Grade(
        [FromBody] GradeExamRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _examService.GradeAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Corrige el examen en el servidor y guarda el intento del alumno para su progreso.
    /// </summary>
    [HttpPost("{id:guid}/attempts")]
    [Authorize]
    [RequestSizeLimit(RequestSizeLimits.ExamAnswers)]
    [ProducesResponseType(typeof(ExamAttemptResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ExamAttemptResultDto>> RecordAttempt(
        Guid id,
        [FromBody] RecordExamAttemptDto request,
        CancellationToken cancellationToken)
    {
        var result = await _activityService.RecordExamAttemptAsync(
            User.GetUserId(),
            id,
            request,
            cancellationToken);

        return Ok(result);
    }
}
