using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Subjects;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class UnitProposalServiceTests
{
    private static readonly Guid SubjectId = Guid.NewGuid();
    private static readonly Guid AuthorId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private const string ValidContent =
        "Contenido de prueba con la longitud mínima necesaria para crear un apunte válido.";

    private readonly Mock<IUnitProposalRepository> _proposals = new();
    private readonly Mock<ISubjectRepository> _subjects = new();
    private readonly Mock<IResourceRepository> _resources = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IContributionQuotaService> _contributionQuota = new();
    private readonly FixedTimeProvider _timeProvider = new(Now);

    public UnitProposalServiceTests()
    {
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private UnitProposalService CreateSut() =>
        new(
            _proposals.Object,
            _subjects.Object,
            _resources.Object,
            _users.Object,
            _unitOfWork.Object,
            _timeProvider,
            _contributionQuota.Object);

    private static Subject BuildSubject()
    {
        var subject = new Subject(SubjectId, "Matemática Discreta", "03621", 1);
        subject.AddUnit(1, "Lógica");
        subject.AddUnit(2, "Conjuntos");
        return subject;
    }

    private static SaveUnitProposalDto BuildRequest(params UnitProposalItemRequest[] items) =>
        new(items.ToList(), "Actualizo el temario");

    private void SetupContext(Subject subject)
    {
        _subjects.Setup(repository => repository.GetByIdAsync(SubjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(subject);
        _users.Setup(repository => repository.GetByIdAsync(AuthorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User(AuthorId, "autor@alumno.unlam.edu.ar", "hash", "Autor"));
        _resources.Setup(repository => repository.GetByUnitAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Resource>());
        _unitOfWork.Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
    }

    private static UnitProposal CreateProposal(Subject subject, params UnitProposalItem[] items) => new(
        Guid.NewGuid(),
        subject.Id,
        AuthorId,
        items,
        "Actualizo el temario",
        Now.UtcDateTime);

    [Fact]
    public async Task CreateAsync_ShouldPersistPendingProposal()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var request = BuildRequest(
            new UnitProposalItemRequest(null, 1, "Lógica"),
            new UnitProposalItemRequest(null, 2, "Conjuntos"));
        var sut = CreateSut();

        var result = await sut.CreateAsync(subject.Id, request, AuthorId);

        result.Status.Should().Be(UnitProposalStatus.Pending);
        result.SubjectName.Should().Be(subject.Name);
        result.AuthorName.Should().Be("Autor");
        result.Units.Should().HaveCount(2);
        _proposals.Verify(
            repository => repository.AddAsync(
                It.Is<UnitProposal>(proposal =>
                    proposal.Status == UnitProposalStatus.Pending &&
                    proposal.AuthorId == AuthorId),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WhenContributionQuotaReached_ShouldThrowRateLimitAndNotPersist()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(AuthorId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RateLimitException("Límite alcanzado.", 3600));
        var sut = CreateSut();

        var act = async () => await sut.CreateAsync(
            SubjectId,
            BuildRequest(new UnitProposalItemRequest(null, 1, "Lógica")),
            AuthorId);

        await act.Should().ThrowAsync<RateLimitException>();
        _proposals.Verify(
            repository => repository.AddAsync(It.IsAny<UnitProposal>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WhenPendingProposalExists_ShouldThrow()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var existing = CreateProposal(subject, new UnitProposalItem(Guid.NewGuid(), null, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetPendingByAuthorAndSubjectAsync(
                AuthorId,
                SubjectId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        var sut = CreateSut();

        var act = async () => await sut.CreateAsync(
            SubjectId,
            BuildRequest(new UnitProposalItemRequest(null, 1, "Lógica")),
            AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*propuesta pendiente*");
        _proposals.Verify(
            repository => repository.AddAsync(It.IsAny<UnitProposal>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WhenExistingUnitBelongsToAnotherSubject_ShouldThrow()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var sut = CreateSut();

        var act = async () => await sut.CreateAsync(
            SubjectId,
            BuildRequest(new UnitProposalItemRequest(Guid.NewGuid(), 1, "Lógica")),
            AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*ya no pertenece*");
    }

    [Fact]
    public async Task UpdateAsync_ShouldReplaceItemsWhilePending()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var existingUnit = subject.Units.Single(unit => unit.UnitNumber == 1);
        var proposal = CreateProposal(
            subject,
            new UnitProposalItem(Guid.NewGuid(), existingUnit.Id, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var sut = CreateSut();

        var result = await sut.UpdateAsync(
            SubjectId,
            proposal.Id,
            BuildRequest(
                new UnitProposalItemRequest(existingUnit.Id, 2, "Lógica y proposiciones"),
                new UnitProposalItemRequest(null, 1, "Introducción")),
            AuthorId);

        result.Units.Should().HaveCount(2);
        result.Units.Select(unit => unit.UnitNumber).Should().ContainInOrder(1, 2);
        proposal.Items.Should().HaveCount(2);
        proposal.UpdatedAt.Should().Be(Now.UtcDateTime);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_WhenAuthorDoesNotMatch_ShouldThrow()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var proposal = CreateProposal(subject, new UnitProposalItem(Guid.NewGuid(), null, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var sut = CreateSut();

        var act = async () => await sut.UpdateAsync(
            SubjectId,
            proposal.Id,
            BuildRequest(new UnitProposalItemRequest(null, 1, "Lógica")),
            Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>().WithMessage("*otro usuario*");
    }

    [Fact]
    public async Task CancelAsync_ShouldRemovePendingProposal()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var proposal = CreateProposal(subject, new UnitProposalItem(Guid.NewGuid(), null, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var sut = CreateSut();

        await sut.CancelAsync(SubjectId, proposal.Id, AuthorId);

        _proposals.Verify(repository => repository.Remove(proposal), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveAsync_ShouldKeepExistingIdsAndApplyRenamesAndNewUnits()
    {
        var subject = BuildSubject();
        var author = new User(AuthorId, "autor@alumno.unlam.edu.ar", "hash", "Autor");
        SetupContext(subject);
        _users.Setup(repository => repository.GetByIdAsync(AuthorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(author);
        var first = subject.Units.Single(unit => unit.UnitNumber == 1);
        var second = subject.Units.Single(unit => unit.UnitNumber == 2);
        var proposal = CreateProposal(
            subject,
            new UnitProposalItem(Guid.NewGuid(), first.Id, 2, "Lógica y proposiciones"),
            new UnitProposalItem(Guid.NewGuid(), second.Id, 3, "Conjuntos y relaciones"),
            new UnitProposalItem(Guid.NewGuid(), null, 1, "Introducción"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var reviewerId = Guid.NewGuid();
        var sut = CreateSut();

        var result = await sut.ApproveAsync(proposal.Id, reviewerId);

        subject.Units.Should().HaveCount(3);
        first.Id.Should().Be(subject.Units.Single(unit => unit.UnitNumber == 2).Id);
        first.Title.Should().Be("Lógica y proposiciones");
        second.Id.Should().Be(subject.Units.Single(unit => unit.UnitNumber == 3).Id);
        subject.Units.Should().ContainSingle(unit => unit.UnitNumber == 1 && unit.Title == "Introducción");
        proposal.Status.Should().Be(UnitProposalStatus.Approved);
        proposal.ReviewedById.Should().Be(reviewerId);
        author.ReputationPoints.Should().Be(UnitProposalService.ReputationPointsPerApprovedUnitProposal);
        result.Status.Should().Be(UnitProposalStatus.Approved);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ApproveAsync_ShouldPreserveOmittedUnitWithResources()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var first = subject.Units.Single(unit => unit.UnitNumber == 1);
        var second = subject.Units.Single(unit => unit.UnitNumber == 2);
        var resource = Resource.CreateNote(
            Guid.NewGuid(),
            second.Id,
            "Apunte de conjuntos",
            ValidContent,
            AuthorId,
            Now.UtcDateTime);
        _resources
            .Setup(repository => repository.GetByUnitAsync(second.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { resource });
        var proposal = CreateProposal(
            subject,
            new UnitProposalItem(Guid.NewGuid(), first.Id, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var sut = CreateSut();

        await sut.ApproveAsync(proposal.Id, Guid.NewGuid());

        subject.Units.Should().Contain(second);
        subject.Units.Should().HaveCount(2);
        _subjects.Verify(
            repository => repository.RemoveUnitAsync(second, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ApproveAsync_ShouldRemoveOmittedUnitWithoutResources()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var first = subject.Units.Single(unit => unit.UnitNumber == 1);
        var second = subject.Units.Single(unit => unit.UnitNumber == 2);
        var proposal = CreateProposal(
            subject,
            new UnitProposalItem(Guid.NewGuid(), first.Id, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var sut = CreateSut();

        await sut.ApproveAsync(proposal.Id, Guid.NewGuid());

        subject.Units.Should().ContainSingle();
        _subjects.Verify(
            repository => repository.RemoveUnitAsync(second, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ApproveAsync_WhenProposalReusesNumberFromPreservedUnit_ShouldThrowConflict()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var first = subject.Units.Single(unit => unit.UnitNumber == 1);
        var resource = Resource.CreateNote(
            Guid.NewGuid(),
            first.Id,
            "Apunte de lógica",
            ValidContent,
            AuthorId,
            Now.UtcDateTime);
        _resources
            .Setup(repository => repository.GetByUnitAsync(first.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { resource });
        var proposal = CreateProposal(
            subject,
            new UnitProposalItem(Guid.NewGuid(), null, 1, "Nueva unidad"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var sut = CreateSut();

        var act = async () => await sut.ApproveAsync(proposal.Id, Guid.NewGuid());

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*contenido asociado*");
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApproveAsync_WhenReviewerIsAuthor_ShouldThrow()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var proposal = CreateProposal(subject, new UnitProposalItem(Guid.NewGuid(), null, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var sut = CreateSut();

        var act = async () => await sut.ApproveAsync(proposal.Id, AuthorId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*tu propia*");
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RejectAsync_ShouldLeaveUnitsUnchanged()
    {
        var subject = BuildSubject();
        SetupContext(subject);
        var proposal = CreateProposal(subject, new UnitProposalItem(Guid.NewGuid(), null, 1, "Lógica"));
        _proposals
            .Setup(repository => repository.GetByIdAsync(proposal.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);
        var reviewerId = Guid.NewGuid();
        var sut = CreateSut();

        var result = await sut.RejectAsync(proposal.Id, reviewerId, "No corresponde");

        subject.Units.Should().HaveCount(2);
        proposal.Status.Should().Be(UnitProposalStatus.Rejected);
        proposal.ReviewNote.Should().Be("No corresponde");
        result.Status.Should().Be(UnitProposalStatus.Rejected);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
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
