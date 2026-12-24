using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Exams;
using UnlamStudy.Application.Dtos.Me;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Exams;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IActivityService" />
public class ActivityService : IActivityService
{
    private readonly IExamRepository _examRepository;
    private readonly IStudyGuideRepository _guideRepository;
    private readonly ISubjectRepository _subjectRepository;
    private readonly IExamAttemptRepository _attemptRepository;
    private readonly IGuideCompletionRepository _completionRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ActivityService(
        IExamRepository examRepository,
        IStudyGuideRepository guideRepository,
        ISubjectRepository subjectRepository,
        IExamAttemptRepository attemptRepository,
        IGuideCompletionRepository completionRepository,
        IUnitOfWork unitOfWork)
    {
        _examRepository = examRepository ?? throw new ArgumentNullException(nameof(examRepository));
        _guideRepository = guideRepository ?? throw new ArgumentNullException(nameof(guideRepository));
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _attemptRepository = attemptRepository ?? throw new ArgumentNullException(nameof(attemptRepository));
        _completionRepository = completionRepository ?? throw new ArgumentNullException(nameof(completionRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public async Task<ExamAttemptResultDto> RecordExamAttemptAsync(
        Guid userId,
        Guid examId,
        RecordExamAttemptDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ExamService.ValidateAnswerBatch(request.Answers);

        var exam = await _examRepository.GetByIdAsync(examId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el examen solicitado.");

        if (!exam.IsApproved)
        {
            throw new KeyNotFoundException("El examen no está disponible para rendirlo.");
        }

        var answers = (request.Answers ?? Array.Empty<ExamAnswerDto>())
            .Where(answer => !string.IsNullOrWhiteSpace(answer.ItemKey))
            .Select(answer => new ExamAnswer(answer.ItemKey, answer.Value ?? string.Empty))
            .ToList();

        var grade = exam.Document.Grade(answers);

        if (grade.Total == 0)
        {
            throw new DomainException("Respondé al menos un ítem antes de corregir.");
        }

        var attempt = new ExamAttempt(
            Guid.NewGuid(),
            userId,
            exam.Id,
            grade.Score,
            grade.Total,
            grade.Percentage,
            grade.Grade);

        await _attemptRepository.AddAsync(attempt, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new ExamAttemptResultDto(
            attempt.Id,
            attempt.Score,
            attempt.Total,
            attempt.Percentage,
            attempt.Grade,
            exam.Document.Scale.Name);
    }

    public async Task<GuideCompletionResultDto> RecordGuideCompletionAsync(
        Guid userId,
        Guid guideId,
        RecordGuideCompletionDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var guide = await _guideRepository.GetByIdAsync(guideId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró la guía solicitada.");

        if (!guide.IsApproved)
        {
            throw new KeyNotFoundException("La guía no está disponible para estudiarla.");
        }

        if (request.TotalQuestions != guide.QuestionCount)
        {
            throw new DomainException(
                $"El total de preguntas informado ({request.TotalQuestions}) no coincide con la guía ({guide.QuestionCount}).");
        }

        var completion = new GuideCompletion(
            Guid.NewGuid(),
            userId,
            guide.Id,
            request.CorrectAnswers,
            request.TotalQuestions);

        await _completionRepository.AddAsync(completion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new GuideCompletionResultDto(
            completion.Id,
            completion.CorrectAnswers,
            completion.TotalQuestions,
            completion.Percentage);
    }

    public async Task<MyActivityDto> GetMyActivityAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var attempts = await _attemptRepository.GetByUserAsync(userId, cancellationToken);
        var completions = await _completionRepository.GetByUserAsync(userId, cancellationToken);

        var subjects = await _subjectRepository.GetAllAsync(cancellationToken);
        var subjectById = subjects.ToDictionary(subject => subject.Id);

        var exams = await _examRepository.GetByStatusAsync(ExamStatus.Approved, cancellationToken);
        var examById = exams.ToDictionary(exam => exam.Id);

        var guides = await _guideRepository.GetByStatusAsync(GuideStatus.Approved, cancellationToken);
        var guideById = guides.ToDictionary(guide => guide.Id);

        var recent = new List<ActivityItemDto>();

        foreach (var attempt in attempts)
        {
            if (!examById.TryGetValue(attempt.ExamId, out var exam))
            {
                continue;
            }

            var subject = subjectById.GetValueOrDefault(exam.SubjectId);
            recent.Add(new ActivityItemDto(
                "Exam",
                exam.Id,
                exam.SubjectId,
                subject?.Name ?? "Sin materia",
                exam.Title,
                attempt.Score,
                attempt.Total,
                attempt.Percentage,
                attempt.Grade,
                attempt.CreatedAt));
        }

        foreach (var completion in completions)
        {
            if (!guideById.TryGetValue(completion.StudyGuideId, out var guide))
            {
                continue;
            }

            var subject = subjectById.GetValueOrDefault(guide.SubjectId);
            recent.Add(new ActivityItemDto(
                "Guide",
                guide.Id,
                guide.SubjectId,
                subject?.Name ?? "Sin materia",
                guide.Title,
                completion.CorrectAnswers,
                completion.TotalQuestions,
                completion.Percentage,
                null,
                completion.CreatedAt));
        }

        var orderedRecent = recent
            .OrderByDescending(item => item.CreatedAt)
            .Take(30)
            .ToList();

        var summary = new LearningSummaryDto(
            attempts.Count,
            completions.Count,
            attempts.Sum(attempt => attempt.Score),
            attempts.Sum(attempt => attempt.Total),
            attempts.Count == 0 ? 0 : (int)Math.Round(attempts.Average(attempt => attempt.Grade), MidpointRounding.AwayFromZero),
            completions.Count == 0
                ? 0
                : (int)Math.Round(completions.Average(completion => completion.Percentage), MidpointRounding.AwayFromZero));

        return new MyActivityDto(summary, orderedRecent, BuildSubjectProgress(attempts, completions, examById, guideById, subjectById));
    }

    private static IReadOnlyList<SubjectProgressDto> BuildSubjectProgress(
        IReadOnlyList<ExamAttempt> attempts,
        IReadOnlyList<GuideCompletion> completions,
        IReadOnlyDictionary<Guid, Exam> examById,
        IReadOnlyDictionary<Guid, StudyGuide> guideById,
        IReadOnlyDictionary<Guid, Subject> subjectById)
    {
        var progress = new Dictionary<Guid, (int Guides, int Exams, List<int> Grades)>();

        foreach (var completion in completions)
        {
            if (!guideById.TryGetValue(completion.StudyGuideId, out var guide))
            {
                continue;
            }

            var current = progress.GetValueOrDefault(guide.SubjectId);
            progress[guide.SubjectId] = (current.Guides + 1, current.Exams, current.Grades ?? new List<int>());
        }

        foreach (var attempt in attempts)
        {
            if (!examById.TryGetValue(attempt.ExamId, out var exam))
            {
                continue;
            }

            var current = progress.GetValueOrDefault(exam.SubjectId);
            var grades = current.Grades ?? new List<int>();
            grades.Add(attempt.Grade);
            progress[exam.SubjectId] = (current.Guides, current.Exams + 1, grades);
        }

        return progress
            .Select(entry =>
            {
                var subject = subjectById.GetValueOrDefault(entry.Key);
                var grades = entry.Value.Grades ?? new List<int>();

                return new SubjectProgressDto(
                    entry.Key,
                    subject?.Name ?? "Sin materia",
                    subject?.Code ?? string.Empty,
                    entry.Value.Guides,
                    entry.Value.Exams,
                    grades.Count == 0 ? 0 : (int)Math.Round(grades.Average(), MidpointRounding.AwayFromZero));
            })
            .OrderBy(item => item.SubjectName)
            .ToList();
    }
}
