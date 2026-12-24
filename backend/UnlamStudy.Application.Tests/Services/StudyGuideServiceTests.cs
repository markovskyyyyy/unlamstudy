using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Guides;
using UnlamStudy.Application.Seed;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Guides;

namespace UnlamStudy.Application.Tests.Services;

public class StudyGuideServiceTests
{
    private readonly Mock<IStudyGuideRepository> _guides = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IContributionQuotaService> _contributionQuota = new();

    public StudyGuideServiceTests()
    {
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private StudyGuideService CreateSut() => new(_guides.Object, _users.Object, _unitOfWork.Object, _contributionQuota.Object);

    private static StudyGuide BuildGuide(
        Guid subjectId,
        Guid uploaderId,
        GuideStatus status = GuideStatus.Pending,
        string? json = null,
        DateTime? createdAt = null)
    {
        var imported = GuideJson.Parse(json ?? SampleJson);
        var guide = new StudyGuide(
            Guid.NewGuid(),
            subjectId,
            imported.Title,
            imported.Description,
            imported.Document,
            uploaderId,
            createdAt);

        if (status == GuideStatus.Approved)
        {
            guide.Approve();
        }
        else if (status == GuideStatus.Rejected)
        {
            guide.Reject();
        }

        return guide;
    }

    private const string SampleJson = """
    {
      "titulo": "Muestra",
      "descripcion": "d",
      "temas": [
        {
          "numero": 1,
          "titulo": "Tema 1",
          "contenido": [ { "tipo": "parrafo", "texto": "Lectura." } ],
          "verdadero_falso": [
            { "enunciado": "Las ONG reparten excedentes.", "respuesta": false, "explicacion": "No los reparten." }
          ],
          "multiple_choice": [
            {
              "enunciado": "¿Qué sector integra la industria?",
              "opciones": ["Primario", "Secundario"],
              "respuesta": "Secundario",
              "explicacion": "Es el sector secundario."
            }
          ]
        }
      ]
    }
    """;

    [Fact]
    public async Task ImportAsync_ShouldPersistAsPendingAndReturnSummary()
    {
        var subjectId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        StudyGuide? captured = null;
        _guides.Setup(repo => repo.AddAsync(It.IsAny<StudyGuide>(), It.IsAny<CancellationToken>()))
            .Callback<StudyGuide, CancellationToken>((guide, _) => captured = guide)
            .Returns(Task.CompletedTask);

        var sut = CreateSut();

        var result = await sut.ImportAsync(
            new CreateStudyGuideDto(subjectId, IntroProjectsGuide.JsonDocument),
            userId);

        result.Status.Should().Be(GuideStatus.Pending);
        result.SubjectId.Should().Be(subjectId);
        result.TopicCount.Should().Be(8);
        result.QuestionCount.Should().Be(97);
        captured.Should().NotBeNull();
        captured!.UploadedById.Should().Be(userId);
        captured.IsApproved.Should().BeFalse();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void SeedRecentMidtermsGuide_ShouldParseAsTwoParciarsWithExplainedQuestions()
    {
        var imported = GuideJson.Parse(RecentMidtermsGuide.JsonDocument);

        imported.Title.Should().Be(RecentMidtermsGuide.Title);
        imported.Document.TopicCount.Should().Be(2);
        imported.Document.QuestionCount.Should().Be(40);
        imported.Document.Topics.Should().OnlyContain(topic =>
            topic.TrueFalse.Count > 0 && topic.MultipleChoice.Count > 0);
        imported.Document.Topics.SelectMany(topic => topic.TrueFalse)
            .Should().OnlyContain(question => !string.IsNullOrWhiteSpace(question.Explanation));
        imported.Document.Topics.SelectMany(topic => topic.MultipleChoice)
            .Should().OnlyContain(question => !string.IsNullOrWhiteSpace(question.Explanation));
    }

    [Fact]
    public async Task ImportAsync_WhenContributionQuotaReached_ShouldThrowRateLimitAndNotPersist()
    {
        var subjectId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(userId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RateLimitException("Límite alcanzado.", 3600));
        var sut = CreateSut();

        var act = () => sut.ImportAsync(new CreateStudyGuideDto(subjectId, SampleJson), userId);

        await act.Should().ThrowAsync<RateLimitException>();
        _guides.Verify(repo => repo.AddAsync(It.IsAny<StudyGuide>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportAsync_WithEmptySubject_ShouldThrow()
    {
        var sut = CreateSut();

        var act = () => sut.ImportAsync(new CreateStudyGuideDto(Guid.Empty, SampleJson), Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>().WithMessage("*materia*");
    }

    [Fact]
    public async Task ImportAsync_WithInvalidJson_ShouldThrowDomainException()
    {
        var sut = CreateSut();

        var act = () => sut.ImportAsync(new CreateStudyGuideDto(Guid.NewGuid(), "{ not json"), Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>();
        _guides.Verify(repo => repo.AddAsync(It.IsAny<StudyGuide>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportAsync_WithoutTitle_ShouldUseFallbackTitle()
    {
        var json = """
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "verdadero_falso": [ { "enunciado": "x", "respuesta": true } ] } ] }
        """;

        var sut = CreateSut();

        var result = await sut.ImportAsync(new CreateStudyGuideDto(Guid.NewGuid(), json), Guid.NewGuid());

        result.Title.Should().Be("Guía sin título");
    }

    [Fact]
    public async Task UpdateAsync_ShouldReplaceDocumentAndReturnSummary()
    {
        var guide = BuildGuide(Guid.NewGuid(), Guid.NewGuid());
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guide);
        var sut = CreateSut();

        var updatedJson = SampleJson.Replace("\"descripcion\": \"d\"", "\"descripcion\": \"nueva\"");
        var result = await sut.UpdateAsync(guide.Id, new UpdateStudyGuideDto(updatedJson));

        result.Description.Should().Be("nueva");
        guide.UpdatedAt.Should().NotBeNull();
        _guides.Verify(repo => repo.Update(guide), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_WhenNotFound_ShouldThrow()
    {
        _guides.Setup(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StudyGuide?)null);
        var sut = CreateSut();

        var act = () => sut.UpdateAsync(Guid.NewGuid(), new UpdateStudyGuideDto(SampleJson));

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GetApprovedBySubjectAsync_ShouldReturnOnlyApprovedOrderedByRecency()
    {
        var subjectId = Guid.NewGuid();
        var uploaderId = Guid.NewGuid();
        var older = BuildGuide(subjectId, uploaderId, GuideStatus.Approved, createdAt: DateTime.UtcNow.AddDays(-2));
        var newer = BuildGuide(subjectId, uploaderId, GuideStatus.Approved, createdAt: DateTime.UtcNow.AddDays(-1));
        var pending = BuildGuide(subjectId, uploaderId);
        _guides.Setup(repo => repo.GetBySubjectAsync(subjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudyGuide> { older, pending, newer });

        var sut = CreateSut();

        var result = await sut.GetApprovedBySubjectAsync(subjectId);

        result.Should().HaveCount(2);
        result.Select(guide => guide.Id).Should().Equal(newer.Id, older.Id);
    }

    [Fact]
    public async Task GetByIdAsync_WhenNotFound_ShouldThrow()
    {
        _guides.Setup(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StudyGuide?)null);
        var sut = CreateSut();

        var act = () => sut.GetByIdAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnDetailWithoutAnswers()
    {
        var guide = BuildGuide(Guid.NewGuid(), Guid.NewGuid(), GuideStatus.Approved);
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guide);
        var sut = CreateSut();

        var detail = await sut.GetByIdAsync(guide.Id);

        detail.Topics.Should().HaveCount(1);
        detail.Topics.Single().TrueFalse.Should().ContainSingle().Which.Statement.Should().NotBeEmpty();
        detail.Topics.Single().MultipleChoice.Single().Options.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetSourceAsync_ShouldReturnCanonicalJsonThatReparses()
    {
        var guide = BuildGuide(Guid.NewGuid(), Guid.NewGuid(), GuideStatus.Approved);
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guide);
        var sut = CreateSut();

        var source = await sut.GetSourceAsync(guide.Id);

        source.Title.Should().Be("Muestra");
        var reparsed = GuideJson.Parse(source.Content);
        reparsed.Title.Should().Be("Muestra");
        reparsed.Document.QuestionCount.Should().Be(2);
    }

    [Fact]
    public async Task ApproveAsync_ShouldApproveAndGrantReputation()
    {
        var uploader = new User(Guid.NewGuid(), "alumno@alumno.unlam.edu.ar", "hash", "Alumno", UserRole.Student);
        var guide = BuildGuide(Guid.NewGuid(), uploader.Id);
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guide);
        _users.Setup(repo => repo.GetByIdAsync(uploader.Id, It.IsAny<CancellationToken>())).ReturnsAsync(uploader);

        var sut = CreateSut();

        var result = await sut.ApproveAsync(guide.Id, Guid.NewGuid());

        result.Status.Should().Be(GuideStatus.Approved);
        uploader.ReputationPoints.Should().Be(StudyGuideService.ReputationPointsPerApprovedGuide);
        _guides.Verify(repo => repo.Update(guide), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveAsync_WhenNotFound_ShouldThrow()
    {
        _guides.Setup(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StudyGuide?)null);
        var sut = CreateSut();

        var act = () => sut.ApproveAsync(Guid.NewGuid(), Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task ApproveAsync_WhenReviewerIsAuthor_ShouldThrow()
    {
        var uploaderId = Guid.NewGuid();
        var guide = BuildGuide(Guid.NewGuid(), uploaderId);
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guide);
        var sut = CreateSut();

        var act = () => sut.ApproveAsync(guide.Id, uploaderId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*propia guía*");
        guide.Status.Should().Be(GuideStatus.Pending);
        _users.Verify(
            repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RejectAsync_ShouldRejectWithoutReputation()
    {
        var guide = BuildGuide(Guid.NewGuid(), Guid.NewGuid());
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guide);
        var sut = CreateSut();

        var result = await sut.RejectAsync(guide.Id);

        result.Status.Should().Be(GuideStatus.Rejected);
        _users.Verify(
            repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetPendingAsync_ShouldReturnPendingGuides()
    {
        var pending = BuildGuide(Guid.NewGuid(), Guid.NewGuid());
        _guides.Setup(repo => repo.GetByStatusAsync(GuideStatus.Pending, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudyGuide> { pending });
        var sut = CreateSut();

        var result = await sut.GetPendingAsync();

        result.Should().ContainSingle().Which.Status.Should().Be(GuideStatus.Pending);
    }

    [Fact]
    public async Task CheckAnswerAsync_ShouldReturnCorrectionWithExplanation()
    {
        var guide = BuildGuide(Guid.NewGuid(), Guid.NewGuid(), GuideStatus.Approved);
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>())).ReturnsAsync(guide);
        var sut = CreateSut();

        var result = await sut.CheckAnswerAsync(
            guide.Id,
            new CheckGuideAnswerDto(1, GuideQuizKind.TrueFalse, 0, "verdadero"));

        result.Correct.Should().BeFalse();
        result.CorrectAnswer.Should().Be("Falso");
        result.Explanation.Should().Be("No los reparten.");
    }

    [Fact]
    public async Task CheckAnswerAsync_WhenNotFound_ShouldThrow()
    {
        _guides.Setup(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StudyGuide?)null);
        var sut = CreateSut();

        var act = () => sut.CheckAnswerAsync(
            Guid.NewGuid(),
            new CheckGuideAnswerDto(1, GuideQuizKind.TrueFalse, 0, "true"));

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}
