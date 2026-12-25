using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Dtos.Subjects;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class SubjectVoteServiceTests
{
    private readonly Mock<ISubjectRepository> _subjects = new();
    private readonly Mock<ISubjectVoteRepository> _votes = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private SubjectVoteService CreateSut() => new(
        _subjects.Object,
        _votes.Object,
        _users.Object,
        _unitOfWork.Object,
        TimeProvider.System);

    private static User BuildStudent(string localPart = "ana.gomez") =>
        new(Guid.NewGuid(), $"{localPart}@alumno.unlam.edu.ar", "hash", "Estudiante UNLaM");

    [Fact]
    public async Task GetBySubjectAsync_ForRegularSubject_ShouldReturnAnonymousAggregatesAndOnlyOwnVote()
    {
        var subject = new Subject(Guid.NewGuid(), "Álgebra y Geometría Analítica I", "03627", 1);
        var currentUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var existingVotes = new[]
        {
            SubjectVote.ForSubject(Guid.NewGuid(), currentUserId, subject.Id, 4, RecommendedModality.Cuatrimestre),
            SubjectVote.ForSubject(Guid.NewGuid(), otherUserId, subject.Id, 6, RecommendedModality.Cuatrimestre),
            SubjectVote.ForSubject(Guid.NewGuid(), Guid.NewGuid(), subject.Id, 5, RecommendedModality.Verano)
        };

        _subjects.Setup(repo => repo.GetByIdAsync(subject.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(subject);
        _votes.Setup(repo => repo.GetBySubjectAsync(subject.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingVotes);

        var sut = CreateSut();
        var authenticatedResult = await sut.GetBySubjectAsync(subject.Id, currentUserId);
        var anonymousResult = await sut.GetBySubjectAsync(subject.Id, null);

        authenticatedResult.IsElectiveSlot.Should().BeFalse();
        authenticatedResult.Electives.Should().BeEmpty();
        authenticatedResult.Summary.Should().NotBeNull();
        authenticatedResult.Summary!.TotalVotes.Should().Be(3);
        authenticatedResult.Summary.AverageDifficulty.Should().Be(5.0);
        authenticatedResult.Summary.RecommendedModality.Should().Be(RecommendedModality.Cuatrimestre);
        authenticatedResult.Summary.DifficultyDistribution.Should().HaveCount(6);
        authenticatedResult.Summary.DifficultyDistribution.Single(item => item.Level == 4).Count.Should().Be(1);
        authenticatedResult.Summary.DifficultyDistribution.Single(item => item.Level == 5).Count.Should().Be(1);
        authenticatedResult.Summary.DifficultyDistribution.Single(item => item.Level == 6).Count.Should().Be(1);
        authenticatedResult.Summary.ModalityDistribution.Single(item => item.Modality == RecommendedModality.Cuatrimestre).Count.Should().Be(2);
        authenticatedResult.Summary.ModalityDistribution.Single(item => item.Modality == RecommendedModality.Verano).Count.Should().Be(1);
        authenticatedResult.Summary.ModalityDistribution.Single(item => item.Modality == RecommendedModality.Libre).Count.Should().Be(0);
        authenticatedResult.Summary.MyVote.Should().NotBeNull();
        authenticatedResult.Summary.MyVote!.Difficulty.Should().Be(4);
        authenticatedResult.Summary.MyVote.RecommendedModality.Should().Be(RecommendedModality.Cuatrimestre);

        anonymousResult.Summary!.MyVote.Should().BeNull();
        anonymousResult.Summary.TotalVotes.Should().Be(3);
    }

    [Fact]
    public async Task UpsertVoteAsync_ForRegularSubject_ShouldCreateThenUpdateWithoutDuplicates()
    {
        var user = BuildStudent();
        var subject = new Subject(Guid.NewGuid(), "Física I", "03628", 1);
        var store = new List<SubjectVote>();

        _users.Setup(repo => repo.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _subjects.Setup(repo => repo.GetByIdAsync(subject.Id, It.IsAny<CancellationToken>())).ReturnsAsync(subject);
        _votes.Setup(repo => repo.GetByUserAndSubjectAsync(user.Id, subject.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => store.FirstOrDefault(v => v.UserId == user.Id && v.SubjectId == subject.Id));
        _votes.Setup(repo => repo.GetBySubjectAsync(subject.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => store.ToList());
        _votes.Setup(repo => repo.AddAsync(It.IsAny<SubjectVote>(), It.IsAny<CancellationToken>()))
            .Callback<SubjectVote, CancellationToken>((vote, _) => store.Add(vote))
            .Returns(Task.CompletedTask);

        var sut = CreateSut();

        var first = await sut.UpsertVoteAsync(
            user.Id,
            subject.Id,
            new UpsertSubjectVoteRequestDto(2, RecommendedModality.Libre));
        var second = await sut.UpsertVoteAsync(
            user.Id,
            subject.Id,
            new UpsertSubjectVoteRequestDto(5, RecommendedModality.Verano));

        store.Should().ContainSingle();
        first.Summary!.TotalVotes.Should().Be(1);
        first.Summary.MyVote!.Difficulty.Should().Be(2);
        second.Summary!.TotalVotes.Should().Be(1);
        second.Summary.AverageDifficulty.Should().Be(5);
        second.Summary.RecommendedModality.Should().Be(RecommendedModality.Verano);
        second.Summary.MyVote!.Difficulty.Should().Be(5);
        _votes.Verify(repo => repo.AddAsync(It.IsAny<SubjectVote>(), It.IsAny<CancellationToken>()), Times.Once);
        _votes.Verify(repo => repo.Update(It.IsAny<SubjectVote>()), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task UpsertVoteAsync_ForElectiveSlots_ShouldDifferentiateBoth03679AndAvoidDuplicatesAcrossSlots()
    {
        var user = BuildStudent("juan.perez");
        var electiveSlot1 = new Subject(Guid.NewGuid(), "Electiva I", "03672", 5);
        var electiveSlot2 = new Subject(Guid.NewGuid(), "Electiva II", "03673", 5);
        var store = new List<SubjectVote>();

        _users.Setup(repo => repo.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _subjects.Setup(repo => repo.GetByIdAsync(electiveSlot1.Id, It.IsAny<CancellationToken>())).ReturnsAsync(electiveSlot1);
        _subjects.Setup(repo => repo.GetByIdAsync(electiveSlot2.Id, It.IsAny<CancellationToken>())).ReturnsAsync(electiveSlot2);
        _votes.Setup(repo => repo.GetByUserAndElectiveAsync(user.Id, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid uid, string key, CancellationToken _) =>
                store.FirstOrDefault(v => v.UserId == uid && v.ElectiveKey == key));
        _votes.Setup(repo => repo.GetByElectiveKeysAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => store.ToList());
        _votes.Setup(repo => repo.AddAsync(It.IsAny<SubjectVote>(), It.IsAny<CancellationToken>()))
            .Callback<SubjectVote, CancellationToken>((vote, _) => store.Add(vote))
            .Returns(Task.CompletedTask);

        var sut = CreateSut();

        // Vota Informática Biomédica (03679) desde Electiva I.
        await sut.UpsertVoteAsync(
            user.Id,
            electiveSlot1.Id,
            new UpsertSubjectVoteRequestDto(3, RecommendedModality.Cuatrimestre, "informatica-biomedica"));

        // Actualiza Informática Biomédica (03679) desde Electiva II -> no duplica.
        await sut.UpsertVoteAsync(
            user.Id,
            electiveSlot2.Id,
            new UpsertSubjectVoteRequestDto(4, RecommendedModality.Verano, "informatica-biomedica"));

        // Vota Visión Artificial (también 03679) -> se guarda por separado.
        var result = await sut.UpsertVoteAsync(
            user.Id,
            electiveSlot1.Id,
            new UpsertSubjectVoteRequestDto(6, RecommendedModality.Libre, "vision-artificial"));

        store.Should().HaveCount(2);
        result.IsElectiveSlot.Should().BeTrue();
        result.Summary.Should().BeNull();
        result.Electives.Should().HaveCount(5);

        var biomed = result.Electives.Single(item => item.Key == "informatica-biomedica");
        biomed.Code.Should().Be("03679");
        biomed.Votes.TotalVotes.Should().Be(1);
        biomed.Votes.AverageDifficulty.Should().Be(4);
        biomed.Votes.RecommendedModality.Should().Be(RecommendedModality.Verano);

        var vision = result.Electives.Single(item => item.Key == "vision-artificial");
        vision.Code.Should().Be("03679");
        vision.Votes.TotalVotes.Should().Be(1);
        vision.Votes.AverageDifficulty.Should().Be(6);
        vision.Votes.RecommendedModality.Should().Be(RecommendedModality.Libre);

        var untouched = result.Electives.Single(item => item.Key == "redes-moviles-e-iot");
        untouched.Votes.TotalVotes.Should().Be(0);
        untouched.Votes.AverageDifficulty.Should().BeNull();
        untouched.Votes.MyVote.Should().BeNull();
    }

    [Fact]
    public async Task UpsertVoteAsync_ValidationErrors_ShouldRejectMissingOrInvalidElectiveKey()
    {
        var user = BuildStudent();
        var electiveSlot = new Subject(Guid.NewGuid(), "Electiva I", "03672", 5);
        var regularSubject = new Subject(Guid.NewGuid(), "Matemática Discreta", "03621", 1);

        _users.Setup(repo => repo.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _subjects.Setup(repo => repo.GetByIdAsync(electiveSlot.Id, It.IsAny<CancellationToken>())).ReturnsAsync(electiveSlot);
        _subjects.Setup(repo => repo.GetByIdAsync(regularSubject.Id, It.IsAny<CancellationToken>())).ReturnsAsync(regularSubject);

        var sut = CreateSut();

        await FluentActions.Invoking(() => sut.UpsertVoteAsync(
                user.Id,
                electiveSlot.Id,
                new UpsertSubjectVoteRequestDto(3, RecommendedModality.Cuatrimestre, null)))
            .Should().ThrowAsync<DomainException>().WithMessage("*electiva*");

        await FluentActions.Invoking(() => sut.UpsertVoteAsync(
                user.Id,
                electiveSlot.Id,
                new UpsertSubjectVoteRequestDto(3, RecommendedModality.Cuatrimestre, "inexistente")))
            .Should().ThrowAsync<DomainException>().WithMessage("*no es válida*");

        await FluentActions.Invoking(() => sut.UpsertVoteAsync(
                user.Id,
                regularSubject.Id,
                new UpsertSubjectVoteRequestDto(3, RecommendedModality.Cuatrimestre, "vision-artificial")))
            .Should().ThrowAsync<DomainException>().WithMessage("*no corresponde a un espacio de electivas*");

        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteVoteAsync_ShouldRemoveOwnVoteForRegularAndElective()
    {
        var user = BuildStudent();
        var regularSubject = new Subject(Guid.NewGuid(), "Sistemas de Numeración", "03625", 1);
        var vote = SubjectVote.ForSubject(Guid.NewGuid(), user.Id, regularSubject.Id, 3, RecommendedModality.Cuatrimestre);
        var store = new List<SubjectVote> { vote };

        _users.Setup(repo => repo.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _subjects.Setup(repo => repo.GetByIdAsync(regularSubject.Id, It.IsAny<CancellationToken>())).ReturnsAsync(regularSubject);
        _votes.Setup(repo => repo.GetByUserAndSubjectAsync(user.Id, regularSubject.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => store.FirstOrDefault());
        _votes.Setup(repo => repo.GetBySubjectAsync(regularSubject.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => store.ToList());
        _votes.Setup(repo => repo.Remove(It.IsAny<SubjectVote>()))
            .Callback<SubjectVote>(item => store.Remove(item));

        var sut = CreateSut();
        var result = await sut.DeleteVoteAsync(user.Id, regularSubject.Id);

        store.Should().BeEmpty();
        result.Summary!.TotalVotes.Should().Be(0);
        result.Summary.MyVote.Should().BeNull();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
