using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Exams;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exams;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IExamService" />
public class ExamService : IExamService
{
    /// <summary>Puntos de reputación otorgados al autor de un examen aprobado.</summary>
    public const int ReputationPointsPerApprovedExam = 10;

    public const int MaxAnswersPerRequest = 200;
    public const int MaxItemKeyLength = 100;
    public const int MaxAnswerValueLength = 1_000;

    private readonly IExamRepository _examRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContributionQuotaService _contributionQuotaService;

    public ExamService(
        IExamRepository examRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IContributionQuotaService contributionQuotaService)
    {
        _examRepository = examRepository ?? throw new ArgumentNullException(nameof(examRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _contributionQuotaService = contributionQuotaService
            ?? throw new ArgumentNullException(nameof(contributionQuotaService));
    }

    public async Task<ExamSummaryDto> ImportAsync(
        CreateExamDto request,
        Guid uploadedById,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.SubjectId == Guid.Empty)
        {
            throw new DomainException("Tenés que indicar la materia del examen.");
        }

        var imported = ExamJson.Parse(request.Content);
        var title = string.IsNullOrWhiteSpace(imported.Title) ? "Examen sin título" : imported.Title;

        var exam = new Exam(
            Guid.NewGuid(),
            request.SubjectId,
            title,
            imported.Description,
            imported.Type,
            imported.Model,
            uploadedById,
            imported.Document);

        await _contributionQuotaService.EnsureCanContributeAsync(uploadedById, cancellationToken);

        await _examRepository.AddAsync(exam, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToSummary(exam);
    }

    public async Task<IReadOnlyList<ExamSummaryDto>> GetApprovedBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default)
    {
        var exams = await _examRepository.GetBySubjectAsync(subjectId, cancellationToken);

        return exams
            .Where(exam => exam.IsApproved)
            .OrderBy(exam => exam.ExamType)
            .ThenBy(exam => exam.Model)
            .ThenByDescending(exam => exam.CreatedAt)
            .Select(ToSummary)
            .ToList();
    }

    public async Task<ExamDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var exam = await _examRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el examen solicitado.");

        return ToDetail(exam);
    }

    public Task<ExamSummaryDto> ApproveAsync(
        Guid id,
        Guid reviewerId,
        CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, approve: true, reason: null, reviewerId, cancellationToken);

    public Task<ExamSummaryDto> RejectAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, approve: false, reason: null, reviewerId: null, cancellationToken);

    public Task<ExamSummaryDto> RejectAsync(Guid id, string? reason, CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, approve: false, reason, reviewerId: null, cancellationToken);

    public async Task<IReadOnlyList<ExamSummaryDto>> GetPendingAsync(CancellationToken cancellationToken = default)
    {
        var exams = await _examRepository.GetByStatusAsync(ExamStatus.Pending, cancellationToken);

        return exams
            .OrderByDescending(exam => exam.CreatedAt)
            .Select(ToSummary)
            .ToList();
    }

    public async Task<ExamGradeResponseDto> GradeAsync(
        GradeExamRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var answers = request.Answers ?? Array.Empty<ExamAnswerDto>();
        ValidateAnswerBatch(answers);

        var byExam = answers
            .Where(answer => answer.ExamId != Guid.Empty && !string.IsNullOrWhiteSpace(answer.ItemKey))
            .GroupBy(answer => answer.ExamId);

        var results = new List<ExamItemResultDto>();
        var score = 0;
        var total = 0;
        GradeScale? scale = null;

        foreach (var group in byExam)
        {
            var exam = await _examRepository.GetByIdAsync(group.Key, cancellationToken)
                ?? throw new KeyNotFoundException("No se encontró uno de los exámenes a corregir.");

            if (!exam.IsApproved)
            {
                throw new KeyNotFoundException("El examen no está disponible para corregir.");
            }

            scale ??= exam.Document.Scale;

            var documentAnswers = group
                .Select(answer => new ExamAnswer(answer.ItemKey, answer.Value ?? string.Empty))
                .ToList();

            var grade = exam.Document.Grade(documentAnswers);

            score += grade.Score;
            total += grade.Total;

            results.AddRange(grade.Results.Select(result => new ExamItemResultDto(
                exam.Id,
                result.ItemKey,
                result.Correct,
                result.Expected,
                result.Given,
                result.Points,
                result.EarnedPoints)));
        }

        var effectiveScale = scale ?? GradeScale.Percentage;

        if (total == 0)
        {
            return new ExamGradeResponseDto(0, 0, 0, effectiveScale.GradeFor(0), effectiveScale.Name, results);
        }

        var percentage = (int)Math.Round(score * 100.0 / total, MidpointRounding.AwayFromZero);

        return new ExamGradeResponseDto(
            score,
            total,
            percentage,
            effectiveScale.GradeFor(percentage),
            effectiveScale.Name,
            results);
    }

    internal static void ValidateAnswerBatch(IReadOnlyList<ExamAnswerDto>? answers)
    {
        if (answers is null)
        {
            return;
        }

        if (answers.Count > MaxAnswersPerRequest)
        {
            throw new DomainException(
                $"No se pueden enviar más de {MaxAnswersPerRequest} respuestas en una corrección.");
        }

        foreach (var answer in answers)
        {
            if (answer is null)
            {
                throw new DomainException("La corrección contiene una respuesta vacía.");
            }

            if ((answer.ItemKey?.Length ?? 0) > MaxItemKeyLength)
            {
                throw new DomainException(
                    $"La clave de ítem no puede superar los {MaxItemKeyLength} caracteres.");
            }

            if ((answer.Value?.Length ?? 0) > MaxAnswerValueLength)
            {
                throw new DomainException(
                    $"La respuesta no puede superar los {MaxAnswerValueLength} caracteres.");
            }
        }
    }

    private async Task<ExamSummaryDto> ChangeStatusAsync(
        Guid id,
        bool approve,
        string? reason,
        Guid? reviewerId,
        CancellationToken cancellationToken)
    {
        var exam = await _examRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el examen solicitado.");

        if (approve)
        {
            if (reviewerId is null || reviewerId == Guid.Empty)
            {
                throw new DomainException("La aprobación debe indicar quién la revisó.");
            }

            if (exam.UploadedById == reviewerId)
            {
                throw new DomainException("No podés aprobar tu propio examen.");
            }

            exam.Approve();
            await GrantReputationAsync(exam.UploadedById, cancellationToken);
        }
        else
        {
            exam.Reject(reason);
        }

        _examRepository.Update(exam);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToSummary(exam);
    }

    private async Task GrantReputationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        user?.AddReputationPoints(ReputationPointsPerApprovedExam);
    }

    private static ExamSummaryDto ToSummary(Exam exam) => new(
        exam.Id,
        exam.SubjectId,
        exam.Title,
        exam.Description,
        exam.ExamType,
        exam.Model,
        exam.Status,
        exam.UploadedById,
        exam.CreatedAt,
        exam.SectionCount,
        exam.ItemCount,
        exam.Document.Scale.Name);

    private static ExamDetailDto ToDetail(Exam exam) => new(
        exam.Id,
        exam.SubjectId,
        exam.Title,
        exam.Description,
        exam.ExamType,
        exam.Model,
        exam.Status,
        exam.UploadedById,
        exam.CreatedAt,
        exam.Document.Scale.Name,
        exam.Document.Sections.Select(ToSectionDto).ToList());

    private static ExamSectionDto ToSectionDto(ExamSection section) => new(
        section.Id,
        section.Type,
        section.Instruction,
        section.Items.Count > 0 ? section.Items[0].Points : 1,
        section.Passage,
        section.Options,
        section.Items
            .Select(item => new ExamItemDto(
                item.Key,
                item.Prompt,
                item.Options,
                item.SelfAssessed,
                item.Points,
                item.SelfAssessed && !string.IsNullOrWhiteSpace(item.Expected) ? item.Expected : null,
                item.SelfAssessed ? item.Steps : Array.Empty<string>(),
                item.SelfAssessed ? item.Answer : null))
            .ToList(),
        section.Script
            .Select(turn => new DialogueTurnDto(turn.Speaker, turn.Text, turn.ItemKey))
            .ToList());
}
