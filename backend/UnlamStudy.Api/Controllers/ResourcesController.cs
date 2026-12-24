using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnlamStudy.Api.Configuration;
using UnlamStudy.Api.Extensions;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Resources;

namespace UnlamStudy.Api.Controllers;

[ApiController]
[Route("api/resources")]
[Authorize]
public class ResourcesController : ControllerBase
{
    private readonly IResourceService _resourceService;
    private readonly INoteService _noteService;

    public ResourcesController(
        IResourceService resourceService,
        INoteService noteService)
    {
        _resourceService = resourceService ?? throw new ArgumentNullException(nameof(resourceService));
        _noteService = noteService ?? throw new ArgumentNullException(nameof(noteService));
    }

    /// <summary>
    /// Crea un recurso con enlace externo (flujo heredado). La interfaz nueva prioriza
    /// los apuntes Markdown creados en <c>POST /api/resources/notes</c>.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting("contributions")]
    [RequestSizeLimit(RequestSizeLimits.ResourceCreate)]
    [ProducesResponseType(typeof(ResourceDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ResourceDto>> Create(
        [FromBody] CreateResourceDto request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var resource = await _resourceService.CreateResourceAsync(request, userId, cancellationToken);

        return CreatedAtAction(nameof(GetByUnit), new { unitId = resource.UnitId }, resource);
    }

    /// <summary>Crea un apunte colaborativo en Markdown. Queda Pending hasta su moderación.</summary>
    [HttpPost("notes")]
    [EnableRateLimiting("contributions")]
    [RequestSizeLimit(RequestSizeLimits.NoteContent)]
    [ProducesResponseType(typeof(ResourceDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ResourceDto>> CreateNote(
        [FromBody] CreateNoteDto request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var note = await _noteService.CreateNoteAsync(request, userId, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = note.Id }, note);
    }

    /// <summary>Lista los recursos y apuntes aprobados de una unidad.</summary>
    [HttpGet("unit/{unitId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ResourceDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ResourceDto>>> GetByUnit(
        Guid unitId,
        CancellationToken cancellationToken)
    {
        var resources = await _resourceService.GetApprovedResourcesByUnitAsync(unitId, cancellationToken);
        return Ok(resources);
    }

    /// <summary>Devuelve un apunte aprobado con su contenido Markdown.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ResourceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResourceDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var note = await _noteService.GetApprovedNoteAsync(id, cancellationToken);
        return Ok(note);
    }

    /// <summary>
    /// Propone una edición sobre un apunte aprobado. El apunte publicado no cambia
    /// hasta que un moderador apruebe la propuesta.
    /// </summary>
    [HttpPost("{id:guid}/proposals")]
    [EnableRateLimiting("contributions")]
    [RequestSizeLimit(RequestSizeLimits.NoteContent)]
    [ProducesResponseType(typeof(NoteEditProposalDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<NoteEditProposalDto>> CreateProposal(
        Guid id,
        [FromBody] CreateNoteEditProposalDto request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var proposal = await _noteService.CreateEditProposalAsync(id, request, userId, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, proposal);
    }
}
