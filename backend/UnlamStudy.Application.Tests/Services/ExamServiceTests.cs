using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Exams;
using UnlamStudy.Application.Seed;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exams;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class ExamServiceTests
{
    private readonly Mock<IExamRepository> _exams = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IContributionQuotaService> _contributionQuota = new();

    public ExamServiceTests()
    {
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private ExamService CreateSut() => new(_exams.Object, _users.Object, _unitOfWork.Object, _contributionQuota.Object);

    private static Exam BuildExam(
        Guid subjectId,
        Guid uploaderId,
        ExamStatus status = ExamStatus.Pending,
        string? json = null)
    {
        var imported = ExamJson.Parse(json ?? EnglishMidTermExams.JsonDocuments[0]);
        var exam = new Exam(
            Guid.NewGuid(),
            subjectId,
            imported.Title,
            imported.Description,
            imported.Type,
            imported.Model,
            uploaderId,
            imported.Document);

        if (status == ExamStatus.Approved)
        {
            exam.Approve();
        }
        else if (status == ExamStatus.Rejected)
        {
            exam.Reject();
        }

        return exam;
    }

    [Fact]
    public async Task ImportAsync_ShouldPersistAsPendingAndReturnSummary()
    {
        var subjectId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        Exam? captured = null;
        _exams.Setup(repo => repo.AddAsync(It.IsAny<Exam>(), It.IsAny<CancellationToken>()))
            .Callback<Exam, CancellationToken>((exam, _) => captured = exam)
            .Returns(Task.CompletedTask);

        var sut = CreateSut();

        var result = await sut.ImportAsync(
            new CreateExamDto(subjectId, EnglishMidTermExams.JsonDocuments[0]),
            userId);

        result.Status.Should().Be(ExamStatus.Pending);
        result.SubjectId.Should().Be(subjectId);
        result.ScaleName.Should().Be(GradeScale.EnglishName);
        result.ItemCount.Should().Be(26);
        captured.Should().NotBeNull();
        captured!.UploadedById.Should().Be(userId);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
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

        var act = () => sut.ImportAsync(
            new CreateExamDto(subjectId, EnglishMidTermExams.JsonDocuments[0]),
            userId);

        await act.Should().ThrowAsync<RateLimitException>();
        _exams.Verify(repo => repo.AddAsync(It.IsAny<Exam>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportAsync_WithEmptySubject_ShouldThrow()
    {
        var sut = CreateSut();

        var act = () => sut.ImportAsync(new CreateExamDto(Guid.Empty, "{}"), Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>().WithMessage("*materia*");
    }

    [Fact]
    public async Task ImportAsync_WithInvalidJson_ShouldThrowDomainException()
    {
        var sut = CreateSut();

        var act = () => sut.ImportAsync(new CreateExamDto(Guid.NewGuid(), "{ not json"), Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>();
        _exams.Verify(repo => repo.AddAsync(It.IsAny<Exam>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetApprovedBySubjectAsync_ShouldReturnOnlyApproved()
    {
        var subjectId = Guid.NewGuid();
        var uploaderId = Guid.NewGuid();
        var approved = BuildExam(subjectId, uploaderId, ExamStatus.Approved);
        var pending = BuildExam(subjectId, uploaderId, ExamStatus.Pending);
        _exams.Setup(repo => repo.GetBySubjectAsync(subjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Exam> { pending, approved });

        var sut = CreateSut();

        var result = await sut.GetApprovedBySubjectAsync(subjectId);

        result.Should().ContainSingle().Which.Id.Should().Be(approved.Id);
    }

    [Fact]
    public async Task GetByIdAsync_WhenNotFound_ShouldThrow()
    {
        _exams.Setup(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Exam?)null);
        var sut = CreateSut();

        var act = () => sut.GetByIdAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnDetailWithoutAnswers()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Approved);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        var sut = CreateSut();

        var detail = await sut.GetByIdAsync(exam.Id);

        detail.Sections.Should().HaveCount(5);
        detail.Sections.Should().OnlyContain(section => section.Items.Count > 0);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldExposeModelOnlyForSelfAssessedItems()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Approved);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        var sut = CreateSut();

        var detail = await sut.GetByIdAsync(exam.Id);

        // Los ítems con corrección automática nunca revelan su respuesta.
        detail.Sections.Single(section => section.Id == "a").Items
            .Should().OnlyContain(item => item.Model == null && item.Steps.Count == 0 && item.Answer == null);

        // Los ítems autoevaluados sí incluyen su resolución modelo (los corrige el alumno).
        var open = detail.Sections.Single(section => section.Id == "e");
        open.Items.Should().HaveCount(4);
        open.Items.Should().OnlyContain(item => item.SelfAssessed && item.Model != null);
        open.Items[0].Model.Should().Be("are often more inclusive than private ones.");
        // Sin pasos ni respuesta final declarados, el desarrollo progresivo queda vacío.
        open.Items.Should().OnlyContain(item => item.Steps.Count == 0 && item.Answer == null);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldExposeDevelopmentStepsAndFinalAnswerForSelfAssessedItems()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Approved, AlgebraFirstPartial.JsonDocument);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        var sut = CreateSut();

        var detail = await sut.GetByIdAsync(exam.Id);

        detail.Sections.Should().HaveCount(4);
        var items = detail.Sections.SelectMany(section => section.Items).ToList();
        items.Should().OnlyContain(item => item.SelfAssessed);
        items.Should().OnlyContain(item => item.Steps.Count >= 3 && !string.IsNullOrWhiteSpace(item.Answer));
        var first = detail.Sections.Single(section => section.Id == "1").Items[0];
        first.Steps[0].Should().Contain("proyección");
        first.Answer.Should().Contain(@"\dfrac{2}{7}");
    }

    [Fact]
    public async Task ApproveAsync_ShouldApproveAndGrantReputation()
    {
        var uploader = new User(Guid.NewGuid(), "alumno@alumno.unlam.edu.ar", "hash", "Alumno", UserRole.Student);
        var exam = BuildExam(Guid.NewGuid(), uploader.Id);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        _users.Setup(repo => repo.GetByIdAsync(uploader.Id, It.IsAny<CancellationToken>())).ReturnsAsync(uploader);

        var sut = CreateSut();

        var result = await sut.ApproveAsync(exam.Id, Guid.NewGuid());

        result.Status.Should().Be(ExamStatus.Approved);
        uploader.ReputationPoints.Should().Be(ExamService.ReputationPointsPerApprovedExam);
        _exams.Verify(repo => repo.Update(exam), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveAsync_WhenReviewerIsUploader_ShouldThrowAndNotSave()
    {
        var uploaderId = Guid.NewGuid();
        var exam = BuildExam(Guid.NewGuid(), uploaderId);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        var sut = CreateSut();

        var act = () => sut.ApproveAsync(exam.Id, uploaderId);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*propio*");
        exam.Status.Should().Be(ExamStatus.Pending);
        _users.Verify(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _exams.Verify(repo => repo.Update(exam), Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApproveAsync_WhenNotFound_ShouldThrow()
    {
        _exams.Setup(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Exam?)null);
        var sut = CreateSut();

        var act = () => sut.ApproveAsync(Guid.NewGuid(), Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task RejectAsync_ShouldRejectWithoutReputation()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid());
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        var sut = CreateSut();

        var result = await sut.RejectAsync(exam.Id);

        result.Status.Should().Be(ExamStatus.Rejected);
        _users.Verify(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetPendingAsync_ShouldReturnPendingExams()
    {
        var pending = BuildExam(Guid.NewGuid(), Guid.NewGuid());
        _exams.Setup(repo => repo.GetByStatusAsync(ExamStatus.Pending, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Exam> { pending });
        var sut = CreateSut();

        var result = await sut.GetPendingAsync();

        result.Should().ContainSingle().Which.Status.Should().Be(ExamStatus.Pending);
    }

    [Fact]
    public async Task GradeAsync_ShouldGradeSingleExamWithEnglishScale()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Approved);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        var sut = CreateSut();

        var result = await sut.GradeAsync(new GradeExamRequestDto(new[]
        {
            new ExamAnswerDto(exam.Id, "a:1", "is")
        }));

        result.Score.Should().Be(3);
        result.Total.Should().Be(3);
        result.Percentage.Should().Be(100);
        result.Grade.Should().Be(10);
        result.ScaleName.Should().Be(GradeScale.EnglishName);
        result.Results.Should().ContainSingle().Which.Correct.Should().BeTrue();
    }

    [Fact]
    public async Task GradeAsync_ShouldAggregateAcrossExams()
    {
        var exam1 = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Approved);
        var exam2 = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Approved);
        _exams.Setup(repo => repo.GetByIdAsync(exam1.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam1);
        _exams.Setup(repo => repo.GetByIdAsync(exam2.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam2);
        var sut = CreateSut();

        var result = await sut.GradeAsync(new GradeExamRequestDto(new[]
        {
            new ExamAnswerDto(exam1.Id, "a:1", "is"),
            new ExamAnswerDto(exam2.Id, "a:1", "is")
        }));

        result.Total.Should().Be(6);
        result.Score.Should().Be(6);
        result.Grade.Should().Be(10);
    }

    [Fact]
    public async Task GradeAsync_WhenExamIsPending_ShouldThrowNotFound()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Pending);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>())).ReturnsAsync(exam);
        var sut = CreateSut();

        var act = () => sut.GradeAsync(new GradeExamRequestDto(new[]
        {
            new ExamAnswerDto(exam.Id, "a:1", "is")
        }));

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GradeAsync_WhenTooManyAnswers_ShouldThrowDomainExceptionWithoutHittingRepository()
    {
        var answers = Enumerable.Range(0, ExamService.MaxAnswersPerRequest + 1)
            .Select(_ => new ExamAnswerDto(Guid.NewGuid(), "a:1", "is"))
            .ToList();
        var sut = CreateSut();

        var act = () => sut.GradeAsync(new GradeExamRequestDto(answers));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*200*");
        _exams.Verify(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GradeAsync_WhenItemKeyExceedsLimit_ShouldThrowDomainException()
    {
        var answer = new ExamAnswerDto(Guid.NewGuid(), new string('k', ExamService.MaxItemKeyLength + 1), "is");
        var sut = CreateSut();

        var act = () => sut.GradeAsync(new GradeExamRequestDto(new[] { answer }));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*100*");
        _exams.Verify(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GradeAsync_WhenAnswerValueExceedsLimit_ShouldThrowDomainException()
    {
        var answer = new ExamAnswerDto(Guid.NewGuid(), "a:1", new string('v', ExamService.MaxAnswerValueLength + 1));
        var sut = CreateSut();

        var act = () => sut.GradeAsync(new GradeExamRequestDto(new[] { answer }));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*1000*");
        _exams.Verify(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GradeAsync_WithNoAnswers_ShouldReturnZeroWithoutHittingRepository()
    {
        var sut = CreateSut();

        var result = await sut.GradeAsync(new GradeExamRequestDto(Array.Empty<ExamAnswerDto>()));

        result.Total.Should().Be(0);
        _exams.Verify(repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
