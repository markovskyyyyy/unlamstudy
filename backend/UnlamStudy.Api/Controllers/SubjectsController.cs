using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnlamStudy.Api.Configuration;
using UnlamStudy.Api.Extensions;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Subjects;

namespace UnlamStudy.Api.Controllers;

[ApiController]
[Route("api/subjects")]
public class SubjectsController : ControllerBase
{
    private const int DefaultYear = 1;

    private readonly ISubjectService _subjectService;
    private readonly IUnitProposalService _unitProposalService;

    public SubjectsController(
        ISubjectService subjectService,
        IUnitProposalService unitProposalService)
    {
        _subjectService = subjectService ?? throw new ArgumentNullException(nameof(subjectService));
        _unitProposalService = unitProposalService ?? throw new ArgumentNullException(nameof(unitProposalService));
    }

    /// <summary>
    /// Lista las materias (por defecto las de primer año) con sus unidades.
    /// Si hay sesión iniciada, marca cuáles registró el usuario como "estoy cursando".
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<SubjectDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SubjectDto>>> GetSubjects(
        [FromQuery] int year,
        CancellationToken cancellationToken)
    {
        var subjects = await _subjectService.GetSubjectsByYearAsync(
            year <= 0 ? DefaultYear : year,
            User.GetUserIdOrNull(),
            cancellationToken);

        return Ok(subjects);
    }

    /// <summary>
    /// Lista todas las materias del plan. Si hay sesión iniciada, marca cuáles
    /// están en curso ("Mis materias") y cuáles fueron aprobadas.
    /// </summary>
    [HttpGet("all")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<SubjectDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SubjectDto>>> GetAllSubjects(
        CancellationToken cancellationToken)
    {
        var subjects = await _subjectService.GetAllSubjectsAsync(
            User.GetUserIdOrNull(),
            cancellationToken);

        return Ok(subjects);
    }

    /// <summary>
    /// Devuelve el árbol completo de correlatividades del plan y el estado académico
    /// calculado de cada materia según las aprobaciones y cursadas del usuario.
    /// </summary>
    [HttpGet("correlatives")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AcademicCorrelativesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AcademicCorrelativesDto>> GetCorrelatives(
        CancellationToken cancellationToken)
    {
        var correlatives = await _subjectService.GetAcademicCorrelativesAsync(
            User.GetUserIdOrNull(),
            cancellationToken);

        return Ok(correlatives);
    }

    /// <summary>
    /// Devuelve el estado académico y las correlativas previas/posteriores de una materia,
    /// cruzándolas con el historial del usuario cuando hay sesión iniciada.
    /// </summary>
    [HttpGet("{id:guid}/correlatives")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SubjectCorrelativeNodeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubjectCorrelativeNodeDto>> GetSubjectCorrelatives(
        Guid id,
        CancellationToken cancellationToken)
    {
        var node = await _subjectService.GetSubjectCorrelativesAsync(
            id,
            User.GetUserIdOrNull(),
            cancellationToken);

        return Ok(node);
    }

    /// <summary>Lista las unidades temáticas de una materia.</summary>
    [HttpGet("{id:guid}/units")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<UnitDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<UnitDto>>> GetUnits(
        Guid id,
        CancellationToken cancellationToken)
    {
        var units = await _subjectService.GetUnitsBySubjectAsync(id, cancellationToken);
        return Ok(units);
    }

    /// <summary>Agrega la materia a "Mis materias" del usuario autenticado.</summary>
    [HttpPost("{id:guid}/mine")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddToMine(Guid id, CancellationToken cancellationToken)
    {
        await _subjectService.AddMySubjectAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }

    /// <summary>Quita la materia de "Mis materias" del usuario autenticado.</summary>
    [HttpDelete("{id:guid}/mine")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RemoveFromMine(Guid id, CancellationToken cancellationToken)
    {
        await _subjectService.RemoveMySubjectAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Marca la materia como aprobada, con o sin nota final. Si ya estaba aprobada,
    /// actualiza la nota sin desaprobar la materia.
    /// </summary>
    [HttpPut("{id:guid}/approval")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkApproved(
        Guid id,
        [FromBody] MarkSubjectApprovedRequestDto request,
        CancellationToken cancellationToken)
    {
        await _subjectService.MarkMySubjectApprovedAsync(
            User.GetUserId(),
            id,
            request.Grade,
            cancellationToken);
        return NoContent();
    }

    /// <summary>Quita la aprobación; la materia queda libre, sin volver a "Mis materias".</summary>
    [HttpDelete("{id:guid}/approval")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ClearApproval(Guid id, CancellationToken cancellationToken)
    {
        await _subjectService.ClearMySubjectApprovalAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Propone una estructura de unidades para la materia. Las unidades existentes
    /// conservan su Id; las nuevas se agregan al aprobarse la propuesta.
    /// </summary>
    [HttpPost("{subjectId:guid}/unit-proposals")]
    [Authorize]
    [EnableRateLimiting("contributions")]
    [RequestSizeLimit(RequestSizeLimits.UnitProposal)]
    [ProducesResponseType(typeof(UnitProposalDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<UnitProposalDto>> CreateUnitProposal(
        Guid subjectId,
        [FromBody] SaveUnitProposalDto request,
        CancellationToken cancellationToken)
    {
        var proposal = await _unitProposalService.CreateAsync(
            subjectId,
            request,
            User.GetUserId(),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, proposal);
    }

    /// <summary>Lista las propuestas de unidades del usuario autenticado para la materia.</summary>
    [HttpGet("{subjectId:guid}/unit-proposals/mine")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<UnitProposalDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<UnitProposalDto>>> GetMyUnitProposals(
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        var proposals = await _unitProposalService.GetMineAsync(
            subjectId,
            User.GetUserId(),
            cancellationToken);

        return Ok(proposals);
    }

    /// <summary>Reemplaza la estructura de una propuesta propia mientras siga pendiente.</summary>
    [HttpPut("{subjectId:guid}/unit-proposals/{proposalId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(UnitProposalDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UnitProposalDto>> UpdateUnitProposal(
        Guid subjectId,
        Guid proposalId,
        [FromBody] SaveUnitProposalDto request,
        CancellationToken cancellationToken)
    {
        var proposal = await _unitProposalService.UpdateAsync(
            subjectId,
            proposalId,
            request,
            User.GetUserId(),
            cancellationToken);

        return Ok(proposal);
    }

    /// <summary>Cancela (elimina) una propuesta propia que todavía está pendiente.</summary>
    [HttpDelete("{subjectId:guid}/unit-proposals/{proposalId:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelUnitProposal(
        Guid subjectId,
        Guid proposalId,
        CancellationToken cancellationToken)
    {
        await _unitProposalService.CancelAsync(
            subjectId,
            proposalId,
            User.GetUserId(),
            cancellationToken);

        return NoContent();
    }
}
