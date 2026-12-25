namespace UnlamStudy.Domain.Enums;

/// <summary>
/// Estado académico calculado de una materia para un estudiante según sus
/// aprobaciones, cursadas actuales y correlatividades del plan.
/// </summary>
public enum SubjectAcademicStatus
{
    /// <summary>El estudiante ya aprobó la materia.</summary>
    Approved,

    /// <summary>El estudiante se encuentra cursando la materia actualmente.</summary>
    InProgress,

    /// <summary>Habilitada para cursar: no tiene correlativas previas o ya aprobó todas las requeridas.</summary>
    Available,

    /// <summary>Bloqueada: falta aprobar al menos una correlativa previa.</summary>
    Blocked
}
