using UnlamStudy.Application.Dtos.Exams;

namespace UnlamStudy.Application.Abstractions.Services;

/// <summary>Casos de uso sobre exámenes: importación, moderación y corrección.</summary>
public interface IExamService
{
    Task<ExamSummaryDto> ImportAsync(CreateExamDto request, Guid uploadedById, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExamSummaryDto>> GetApprovedBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default);

    Task<ExamDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Aprueba un examen; el revisor no puede ser su propio autor.</summary>
    Task<ExamSummaryDto> ApproveAsync(
        Guid id,
        Guid reviewerId,
        CancellationToken cancellationToken = default);

    Task<ExamSummaryDto> RejectAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Rechaza el examen dejando un motivo visible para su autor.</summary>
    Task<ExamSummaryDto> RejectAsync(Guid id, string? reason, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExamSummaryDto>> GetPendingAsync(CancellationToken cancellationToken = default);

    Task<ExamGradeResponseDto> GradeAsync(GradeExamRequestDto request, CancellationToken cancellationToken = default);
}
