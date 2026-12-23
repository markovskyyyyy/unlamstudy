using System.ComponentModel.DataAnnotations;
using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Application.Dtos.Friends;

/// <summary>Estado de la relación entre el usuario autenticado y otro estudiante.</summary>
public enum FriendRelationshipStatus
{
    None = 0,
    OutgoingPending = 1,
    IncomingPending = 2,
    Friends = 3
}

/// <summary>Solicitud para enviar una invitación de amistad a otro estudiante.</summary>
public record SendFriendRequestDto(
    [Required(ErrorMessage = "El estudiante destinatario es obligatorio.")]
    Guid AddresseeId);

/// <summary>
/// Resultado del buscador de compañeros. No expone materias ni progreso para preservar
/// la privacidad entre usuarios que aún no son amigos aceptados.
/// </summary>
public record StudentSearchResultDto(
    Guid UserId,
    string FullName,
    string EmailHint,
    string Role,
    int ReputationPoints,
    FriendRelationshipStatus RelationshipStatus,
    Guid? FriendshipId);

/// <summary>Detalle de una solicitud de amistad entrante o saliente.</summary>
public record FriendRequestDto(
    Guid FriendshipId,
    Guid UserId,
    string FullName,
    string EmailHint,
    string Role,
    int ReputationPoints,
    string Direction,
    FriendshipStatus Status,
    DateTime CreatedAt);

/// <summary>Solicitudes pendientes agrupadas por recibidas y enviadas.</summary>
public record FriendRequestsOverviewDto(
    IReadOnlyList<FriendRequestDto> Incoming,
    IReadOnlyList<FriendRequestDto> Outgoing);

/// <summary>Materia en curso de un amigo aceptado, indicando si ambos la cursan.</summary>
public record FriendSubjectBadgeDto(
    Guid SubjectId,
    string Name,
    string Code,
    int Year,
    bool IsSharedWithMe);

/// <summary>Resumen de un amigo aceptado para el listado principal.</summary>
public record FriendSummaryDto(
    Guid FriendshipId,
    Guid UserId,
    string FullName,
    string EmailHint,
    string Role,
    int ReputationPoints,
    DateTime FriendsSince,
    int CurrentSubjectsCount,
    int ApprovedSubjectsCount,
    int CommonCurrentSubjectsCount,
    IReadOnlyList<FriendSubjectBadgeDto> CurrentSubjects);

/// <summary>Materia aprobada por un amigo aceptado.</summary>
public record FriendApprovedSubjectDto(
    Guid SubjectId,
    string Name,
    string Code,
    int Year,
    int? Grade,
    DateTime ApprovedAt,
    bool IsApprovedByMe);

/// <summary>Actividad de práctica (exámenes y guías) de un amigo en una materia.</summary>
public record FriendSubjectActivityDto(
    Guid SubjectId,
    string SubjectName,
    string SubjectCode,
    int GuidesCompleted,
    int ExamsTaken,
    int AverageGrade);

/// <summary>Comparativa rápida entre el avance del usuario autenticado y el de su amigo.</summary>
public record FriendComparisonDto(
    int MyCurrentSubjectsCount,
    int MyApprovedSubjectsCount,
    int MyExamAttempts,
    int MyGuidesCompleted,
    int SharedApprovedSubjectsCount,
    IReadOnlyList<FriendSubjectBadgeDto> SharedCurrentSubjects);

/// <summary>Vista completa del progreso compartido, accesible únicamente entre amigos aceptados.</summary>
public record FriendSharedProgressDto(
    Guid FriendshipId,
    Guid UserId,
    string FullName,
    string EmailHint,
    string Role,
    int ReputationPoints,
    DateTime FriendsSince,
    int TotalCurriculumSubjects,
    int ApprovedSubjectsCount,
    int CurrentSubjectsCount,
    double? AverageSubjectGrade,
    int CommonCurrentSubjectsCount,
    int ExamAttempts,
    int GuidesCompleted,
    int AverageExamGrade,
    int AverageGuidePercentage,
    IReadOnlyList<FriendSubjectBadgeDto> CurrentSubjects,
    IReadOnlyList<FriendApprovedSubjectDto> ApprovedSubjects,
    IReadOnlyList<FriendSubjectActivityDto> SubjectActivity,
    FriendComparisonDto Comparison);
