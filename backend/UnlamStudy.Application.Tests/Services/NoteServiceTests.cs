using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Resources;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class NoteServiceTests
{
    private static readonly Guid UnitId = Guid.NewGuid();
    private static readonly Guid SubjectId = Guid.NewGuid();
    private static readonly Guid AuthorId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private const string ValidContent =
        "# Tema principal\n\nEste contenido tiene más de cincuenta caracteres para pasar la validación mínima.";

    private readonly Mock<IResourceRepository> _resources = new();
    private readonly Mock<INoteEditProposalRepository> _proposals = new();
    private readonly Mock<ISubjectRepository> _subjects = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IContributionQuotaService> _contributionQuota = new();
    private readonly FixedTimeProvider _timeProvider = new(Now);

    public NoteServiceTests()
    {
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private NoteService CreateSut() =>
        new(
            _resources.Object,
            _proposals.Object,
            _subjects.Object,
            _users.Object,
            _unitOfWork.Object,
            _timeProvider,
            _contributionQuota.Object);

    private static Resource CreateApprovedNote(string content = ValidContent)
    {
        var note = Resource.CreateNote(
            Guid.NewGuid(),
            UnitId,
            "Apunte de prueba",
            content,
            AuthorId,
            Now.UtcDateTime);
        note.Approve(Now.UtcDateTime);
        return note;
    }

    private static NoteEditProposal CreateProposal(Resource note, string content = ValidContent)
        => new(
            Guid.NewGuid(),
            note.Id,
            AuthorId,
            "Apunte actualizado",
            content,
            "Corrijo y amplío el contenido",
            note.Version,
            Now.UtcDateTime);

    private void SetupContext()
    {
        _subjects.Setup(s => s.GetUnitAsync(UnitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Unit(UnitId, SubjectId, 1, "Unidad 1"));
        _subjects.Setup(s => s.GetByIdAsync(SubjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Subject(SubjectId, "Álgebra", "ALG", 1));
        _users.Setup(u => u.GetByIdAsync(AuthorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User(AuthorId, "autor@alumno.unlam.edu.ar", "hash", "Autor"));
    }

    [Fact]
    public async Task CreateNoteAsync_ShouldPersistPendingNote()
    {
        _subjects.Setup(s => s.GetUnitAsync(UnitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Unit(UnitId, SubjectId, 1, "Unidad 1"));
        var sut = CreateSut();

        var result = await sut.CreateNoteAsync(
            new CreateNoteDto(UnitId, "Apunte de prueba", ValidContent),
            AuthorId);

        result.Status.Should().Be(ResourceStatus.Pending);
        result.ResourceType.Should().Be(ResourceType.Note);
        result.Content.Should().Be(ValidContent);
        result.Version.Should().Be(1);
        _resources.Verify(
            r => r.AddAsync(It.Is<Resource>(note => note.IsNote && note.Status == ResourceStatus.Pending), It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateNoteAsync_WhenUnitDoesNotExist_ShouldThrow()
    {
        _subjects.Setup(s => s.GetUnitAsync(UnitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Unit?)null);
        var sut = CreateSut();

        var act = async () => await sut.CreateNoteAsync(
            new CreateNoteDto(UnitId, "Apunte de prueba", ValidContent),
            AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*unidad*");
        _resources.Verify(r => r.AddAsync(It.IsAny<Resource>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateNoteAsync_WhenDailyLimitReached_ShouldThrowRateLimit()
    {
        _subjects.Setup(s => s.GetUnitAsync(UnitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Unit(UnitId, SubjectId, 1, "Unidad 1"));
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(AuthorId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RateLimitException("Límite alcanzado.", 3600));
        var sut = CreateSut();

        var act = async () => await sut.CreateNoteAsync(
            new CreateNoteDto(UnitId, "Apunte de prueba", ValidContent),
            AuthorId);

        await act.Should().ThrowAsync<RateLimitException>();
        _resources.Verify(r => r.AddAsync(It.IsAny<Resource>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateEditProposalAsync_WhenDailyLimitReached_ShouldThrowRateLimit()
    {
        var note = CreateApprovedNote();
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(AuthorId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RateLimitException("Límite alcanzado.", 3600));
        var sut = CreateSut();

        var act = async () => await sut.CreateEditProposalAsync(
            note.Id,
            new CreateNoteEditProposalDto("Apunte actualizado", ValidContent, null),
            AuthorId);

        await act.Should().ThrowAsync<RateLimitException>();
        _proposals.Verify(p => p.AddAsync(It.IsAny<NoteEditProposal>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateEditProposalAsync_ShouldPersistPendingProposal()
    {
        var note = CreateApprovedNote();
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        SetupContext();
        var sut = CreateSut();

        var result = await sut.CreateEditProposalAsync(
            note.Id,
            new CreateNoteEditProposalDto("Apunte actualizado", ValidContent, "Corrijo y amplío"),
            AuthorId);

        result.Status.Should().Be(NoteProposalStatus.Pending);
        result.BaseVersion.Should().Be(1);
        result.CurrentContent.Should().Be(ValidContent);
        result.ProposedContent.Should().Be(ValidContent);
        _proposals.Verify(
            p => p.AddAsync(It.Is<NoteEditProposal>(proposal => proposal.Status == NoteProposalStatus.Pending), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateEditProposalAsync_WhenPendingProposalExists_ShouldThrow()
    {
        var note = CreateApprovedNote();
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        _proposals.Setup(p => p.GetPendingByAuthorAndResourceAsync(AuthorId, note.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateProposal(note));
        var sut = CreateSut();

        var act = async () => await sut.CreateEditProposalAsync(
            note.Id,
            new CreateNoteEditProposalDto("Apunte actualizado", ValidContent, null),
            AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*propuesta pendiente*");
        _proposals.Verify(p => p.AddAsync(It.IsAny<NoteEditProposal>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateEditProposalAsync_OnPendingNote_ShouldThrow()
    {
        var note = Resource.CreateNote(Guid.NewGuid(), UnitId, "Apunte de prueba", ValidContent, AuthorId);
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        var sut = CreateSut();

        var act = async () => await sut.CreateEditProposalAsync(
            note.Id,
            new CreateNoteEditProposalDto("Apunte actualizado", ValidContent, null),
            AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*aprobado*");
    }

    [Fact]
    public async Task CreateEditProposalAsync_WhenNothingChanges_ShouldThrow()
    {
        var note = CreateApprovedNote();
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        var sut = CreateSut();

        var act = async () => await sut.CreateEditProposalAsync(
            note.Id,
            new CreateNoteEditProposalDto(note.Title, note.Content!, null),
            AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*no introduce cambios*");
        _proposals.Verify(p => p.AddAsync(It.IsAny<NoteEditProposal>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApproveProposalAsync_ShouldApplyContentAndGrantReputation()
    {
        var note = CreateApprovedNote();
        var proposal = CreateProposal(note, "# Contenido mejorado\n\nEste contenido actualizado también supera el mínimo requerido.");
        var reviewerId = Guid.NewGuid();
        var author = new User(AuthorId, "autor@alumno.unlam.edu.ar", "hash", "Autor");

        _proposals.Setup(p => p.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>())).ReturnsAsync(proposal);
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        SetupContext();
        _users.Setup(u => u.GetByIdAsync(AuthorId, It.IsAny<CancellationToken>())).ReturnsAsync(author);
        var sut = CreateSut();

        var result = await sut.ApproveProposalAsync(proposal.Id, reviewerId);

        note.Version.Should().Be(2);
        note.Content.Should().Be(proposal.ProposedContent);
        note.LastEditorId.Should().Be(AuthorId);
        proposal.Status.Should().Be(NoteProposalStatus.Approved);
        proposal.ReviewedById.Should().Be(reviewerId);
        author.ReputationPoints.Should().Be(NoteService.ReputationPointsPerApprovedEdit);
        result.Status.Should().Be(NoteProposalStatus.Approved);
        result.IsStale.Should().BeFalse();
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveProposalAsync_WhenVersionChanged_ShouldThrowConflict()
    {
        var note = CreateApprovedNote();
        var proposal = CreateProposal(note);
        note.ApplyEdit("Apunte actualizado", ValidContent, Guid.NewGuid(), Now.UtcDateTime);
        _proposals.Setup(p => p.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>())).ReturnsAsync(proposal);
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        var sut = CreateSut();

        var act = async () => await sut.ApproveProposalAsync(proposal.Id, Guid.NewGuid());

        await act.Should().ThrowAsync<ConflictException>();
        note.Version.Should().Be(2);
        proposal.Status.Should().Be(NoteProposalStatus.Pending);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApproveProposalAsync_WhenReviewerIsAuthor_ShouldThrow()
    {
        var note = CreateApprovedNote();
        var proposal = CreateProposal(note);
        _proposals.Setup(p => p.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>())).ReturnsAsync(proposal);
        var sut = CreateSut();

        var act = async () => await sut.ApproveProposalAsync(proposal.Id, AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*tu propia*");
        note.Version.Should().Be(1);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RejectProposalAsync_ShouldLeaveNoteUnchanged()
    {
        var note = CreateApprovedNote();
        var proposal = CreateProposal(note);
        var reviewerId = Guid.NewGuid();
        _proposals.Setup(p => p.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>())).ReturnsAsync(proposal);
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        SetupContext();
        var sut = CreateSut();

        var result = await sut.RejectProposalAsync(proposal.Id, reviewerId, "No aporta contenido nuevo");

        note.Version.Should().Be(1);
        note.Content.Should().Be(ValidContent);
        proposal.Status.Should().Be(NoteProposalStatus.Rejected);
        proposal.ReviewNote.Should().Be("No aporta contenido nuevo");
        result.Status.Should().Be(NoteProposalStatus.Rejected);
    }

    [Fact]
    public async Task GetApprovedNoteAsync_WhenNoteIsPending_ShouldThrowNotFound()
    {
        var note = Resource.CreateNote(Guid.NewGuid(), UnitId, "Apunte de prueba", ValidContent, AuthorId);
        _resources.Setup(r => r.GetByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);
        var sut = CreateSut();

        var act = async () => await sut.GetApprovedNoteAsync(note.Id);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
