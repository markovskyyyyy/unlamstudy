using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Entities;

/// <summary>
/// Relación de correlatividad entre una materia posterior (<see cref="SubjectId"/>)
/// y una materia previa requerida (<see cref="PrerequisiteSubjectId"/>).
/// </summary>
public class SubjectPrerequisite
{
    public Guid Id { get; private set; }

    /// <summary>Id de la materia que exige la correlativa.</summary>
    public Guid SubjectId { get; private set; }

    /// <summary>Id de la materia previa requerida.</summary>
    public Guid PrerequisiteSubjectId { get; private set; }

    // Constructor requerido por EF Core.
    private SubjectPrerequisite()
    {
    }

    public SubjectPrerequisite(Guid id, Guid subjectId, Guid prerequisiteSubjectId)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El Id de la correlatividad no puede ser un Guid vacío.");
        }

        if (subjectId == Guid.Empty)
        {
            throw new DomainException("El Id de la materia no puede ser un Guid vacío.");
        }

        if (prerequisiteSubjectId == Guid.Empty)
        {
            throw new DomainException("El Id de la materia correlativa no puede ser un Guid vacío.");
        }

        if (subjectId == prerequisiteSubjectId)
        {
            throw new DomainException("Una materia no puede ser correlativa de sí misma.");
        }

        Id = id;
        SubjectId = subjectId;
        PrerequisiteSubjectId = prerequisiteSubjectId;
    }
}
