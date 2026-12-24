using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Dtos.Exams;
using UnlamStudy.Application.Dtos.Me;
using UnlamStudy.Application.Seed;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Exams;
using UnlamStudy.Domain.Guides;

namespace UnlamStudy.Application.Tests.Services;

public class ActivityServiceTests
{
    private const string SampleGuideJson = """
    {
      "titulo": "Guía de práctica",
      "descripcion": "Conceptos básicos",
      "temas": [
        {
          "numero": 1,
          "titulo": "Tema 1",
          "contenido": [ { "tipo": "parrafo", "texto": "Lectura." } ],
          "verdadero_falso": [
            { "enunciado": "La Tierra es plana.", "respuesta": false, "explicacion": "No." }
          ],
          "multiple_choice": [
            {
              "enunciado": "¿Cuánto es 2 + 2?",
              "opciones": ["3", "4"],
              "respuesta": "4",
              "explicacion": "Cuatro."
            }
          ]
        }
      ]
    }
    """;

    private readonly Mock<IExamRepository> _exams = new();
    private readonly Mock<IStudyGuideRepository> _guides = new();
    private readonly Mock<ISubjectRepository> _subjects = new();
    private readonly Mock<IExamAttemptRepository> _attempts = new();
    private readonly Mock<IGuideCompletionRepository> _completions = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private ActivityService CreateSut() => new(
        _exams.Object,
        _guides.Object,
        _subjects.Object,
        _attempts.Object,
        _completions.Object,
        _unitOfWork.Object);

    private static Exam BuildExam(Guid subjectId, Guid uploaderId, ExamStatus status = ExamStatus.Approved)
    {
        var imported = ExamJson.Parse(EnglishMidTermExams.JsonDocuments[0]);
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

        return exam;
    }

    private static StudyGuide BuildGuide(Guid subjectId, Guid uploaderId, GuideStatus status = GuideStatus.Approved)
    {
        var imported = GuideJson.Parse(SampleGuideJson);
        var guide = new StudyGuide(
            Guid.NewGuid(),
            subjectId,
            imported.Title,
            imported.Description,
            imported.Document,
            uploaderId);

        if (status == GuideStatus.Approved)
        {
            guide.Approve();
        }

        return guide;
    }

    [Fact]
    public async Task RecordExamAttemptAsync_ShouldPersistAttemptAndReturnResult()
    {
        var userId = Guid.NewGuid();
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid());
        var item = exam.Document.Items.First();
        ExamAttempt? captured = null;

        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(exam);
        _attempts.Setup(repo => repo.AddAsync(It.IsAny<ExamAttempt>(), It.IsAny<CancellationToken>()))
            .Callback<ExamAttempt, CancellationToken>((attempt, _) => captured = attempt)
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var sut = CreateSut();
        var result = await sut.RecordExamAttemptAsync(
            userId,
            exam.Id,
            new RecordExamAttemptDto(new[] { new ExamAnswerDto(exam.Id, item.Key, item.Expected) }));

        captured.Should().NotBeNull();
        captured!.UserId.Should().Be(userId);
        captured.ExamId.Should().Be(exam.Id);
        captured.Score.Should().Be(item.Points);
        result.Score.Should().Be(item.Points);
        result.Total.Should().Be(item.Points);
        result.Grade.Should().Be(10);
        result.ScaleName.Should().Be(exam.Document.Scale.Name);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RecordExamAttemptAsync_WhenExamIsPending_ShouldThrow()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid(), ExamStatus.Pending);
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(exam);

        var sut = CreateSut();

        var act = () => sut.RecordExamAttemptAsync(
            Guid.NewGuid(),
            exam.Id,
            new RecordExamAttemptDto(Array.Empty<ExamAnswerDto>()));

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _attempts.Verify(
            repo => repo.AddAsync(It.IsAny<ExamAttempt>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RecordExamAttemptAsync_WithoutAnswers_ShouldThrowDomainException()
    {
        var exam = BuildExam(Guid.NewGuid(), Guid.NewGuid());
        _exams.Setup(repo => repo.GetByIdAsync(exam.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(exam);

        var sut = CreateSut();

        var act = () => sut.RecordExamAttemptAsync(
            Guid.NewGuid(),
            exam.Id,
            new RecordExamAttemptDto(Array.Empty<ExamAnswerDto>()));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*al menos un ítem*");
    }

    [Fact]
    public async Task RecordExamAttemptAsync_WhenTooManyAnswers_ShouldThrowDomainExceptionWithoutHittingRepository()
    {
        var answers = Enumerable.Range(0, ExamService.MaxAnswersPerRequest + 1)
            .Select(_ => new ExamAnswerDto(Guid.NewGuid(), "a:1", "is"))
            .ToList();
        var sut = CreateSut();

        var act = () => sut.RecordExamAttemptAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new RecordExamAttemptDto(answers));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*200*");
        _exams.Verify(
            repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _attempts.Verify(
            repo => repo.AddAsync(It.IsAny<ExamAttempt>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RecordExamAttemptAsync_WhenAnswerValueExceedsLimit_ShouldThrowDomainExceptionWithoutHittingRepository()
    {
        var answer = new ExamAnswerDto(Guid.NewGuid(), "a:1", new string('x', ExamService.MaxAnswerValueLength + 1));
        var sut = CreateSut();

        var act = () => sut.RecordExamAttemptAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new RecordExamAttemptDto(new[] { answer }));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*1000*");
        _exams.Verify(
            repo => repo.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RecordGuideCompletionAsync_ShouldPersistCompletionAndReturnPercentage()
    {
        var userId = Guid.NewGuid();
        var guide = BuildGuide(Guid.NewGuid(), Guid.NewGuid());
        GuideCompletion? captured = null;

        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(guide);
        _completions.Setup(repo => repo.AddAsync(It.IsAny<GuideCompletion>(), It.IsAny<CancellationToken>()))
            .Callback<GuideCompletion, CancellationToken>((completion, _) => captured = completion)
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var sut = CreateSut();
        var result = await sut.RecordGuideCompletionAsync(
            userId,
            guide.Id,
            new RecordGuideCompletionDto(1, guide.QuestionCount));

        captured.Should().NotBeNull();
        captured!.UserId.Should().Be(userId);
        captured.StudyGuideId.Should().Be(guide.Id);
        captured.CorrectAnswers.Should().Be(1);
        result.TotalQuestions.Should().Be(guide.QuestionCount);
        result.Percentage.Should().Be(50);
    }

    [Fact]
    public async Task RecordGuideCompletionAsync_WithMismatchedTotal_ShouldThrowDomainException()
    {
        var guide = BuildGuide(Guid.NewGuid(), Guid.NewGuid());
        _guides.Setup(repo => repo.GetByIdAsync(guide.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(guide);

        var sut = CreateSut();

        var act = () => sut.RecordGuideCompletionAsync(
            Guid.NewGuid(),
            guide.Id,
            new RecordGuideCompletionDto(1, guide.QuestionCount + 1));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*no coincide*");
    }

    [Fact]
    public async Task GetMyActivityAsync_ShouldAggregateAttemptsCompletionsAndSubjectProgress()
    {
        var userId = Guid.NewGuid();
        var subject = new Subject(Guid.NewGuid(), "Álgebra", "MAT1", 1);
        var exam = BuildExam(subject.Id, Guid.NewGuid());
        var guide = BuildGuide(subject.Id, Guid.NewGuid());
        var attempt = new ExamAttempt(Guid.NewGuid(), userId, exam.Id, 8, 10, 80, 8);
        var completion = new GuideCompletion(Guid.NewGuid(), userId, guide.Id, 3, 5);

        _attempts.Setup(repo => repo.GetByUserAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { attempt });
        _completions.Setup(repo => repo.GetByUserAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { completion });
        _subjects.Setup(repo => repo.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { subject });
        _exams.Setup(repo => repo.GetByStatusAsync(ExamStatus.Approved, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { exam });
        _guides.Setup(repo => repo.GetByStatusAsync(GuideStatus.Approved, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { guide });

        var sut = CreateSut();
        var result = await sut.GetMyActivityAsync(userId);

        result.Summary.ExamAttempts.Should().Be(1);
        result.Summary.GuidesCompleted.Should().Be(1);
        result.Summary.TotalPointsEarned.Should().Be(8);
        result.Summary.TotalPointsPossible.Should().Be(10);
        result.Summary.AverageExamGrade.Should().Be(8);
        result.Summary.AverageGuidePercentage.Should().Be(60);
        result.Recent.Should().HaveCount(2);
        result.Recent.Should().ContainSingle(item => item.Type == "Exam" && item.Grade == 8);
        result.Recent.Should().ContainSingle(item => item.Type == "Guide" && item.Percentage == 60);

        var progress = result.Subjects.Should().ContainSingle().Subject;
        progress.SubjectId.Should().Be(subject.Id);
        progress.GuidesCompleted.Should().Be(1);
        progress.ExamsTaken.Should().Be(1);
        progress.AverageGrade.Should().Be(8);
    }
}
