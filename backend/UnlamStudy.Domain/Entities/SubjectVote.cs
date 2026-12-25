using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Entities;

/// <summary>
/// Voto anónimo de un estudiante sobre la dificultad y modalidad recomendada de una materia
/// regular (<see cref="SubjectId"/>) o de una electiva específica (<see cref="ElectiveKey"/>).
/// Ambos destinos son mutuamente excluyentes para evitar duplicados y diferenciar cada
/// electiva aunque compartan el mismo código de plan.
/// </summary>
public class SubjectVote
{
    public const int MinimumDifficulty = 1;
    public const int MaximumDifficulty = 6;
    public const int MaxElectiveKeyLength = 80;

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid? SubjectId { get; private set; }

    public string? ElectiveKey { get; private set; }

    public int Difficulty { get; private set; }

    public RecommendedModality RecommendedModality { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    // Constructor requerido por EF Core.
    private SubjectVote()
    {
    }

    private SubjectVote(
        Guid id,
        Guid userId,
        Guid? subjectId,
        string? electiveKey,
        int difficulty,
        RecommendedModality recommendedModality,
        DateTime? timestamp)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El Id del voto no puede ser un Guid vacío.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("El Id del usuario no puede ser un Guid vacío.");
        }

        EnsureValidDifficulty(difficulty);
        EnsureValidModality(recommendedModality);

        var utcNow = NormalizeUtc(timestamp ?? DateTime.UtcNow);

        Id = id;
        UserId = userId;
        SubjectId = subjectId;
        ElectiveKey = electiveKey;
        Difficulty = difficulty;
        RecommendedModality = recommendedModality;
        CreatedAt = utcNow;
        UpdatedAt = utcNow;
    }

    /// <summary>Crea un voto asociado a una materia regular del plan.</summary>
    public static SubjectVote ForSubject(
        Guid id,
        Guid userId,
        Guid subjectId,
        int difficulty,
        RecommendedModality recommendedModality,
        DateTime? timestamp = null)
    {
        if (subjectId == Guid.Empty)
        {
            throw new DomainException("El Id de la materia no puede ser un Guid vacío.");
        }

        return new SubjectVote(
            id,
            userId,
            subjectId,
            electiveKey: null,
            difficulty,
            recommendedModality,
            timestamp);
    }

    /// <summary>Crea un voto asociado a una materia electiva identificada por su clave única.</summary>
    public static SubjectVote ForElective(
        Guid id,
        Guid userId,
        string electiveKey,
        int difficulty,
        RecommendedModality recommendedModality,
        DateTime? timestamp = null)
    {
        var normalizedKey = NormalizeElectiveKey(electiveKey);

        return new SubjectVote(
            id,
            userId,
            subjectId: null,
            normalizedKey,
            difficulty,
            recommendedModality,
            timestamp);
    }

    /// <summary>Actualiza la dificultad y modalidad recomendada conservando la fecha de creación.</summary>
    public void Update(
        int difficulty,
        RecommendedModality recommendedModality,
        DateTime? updatedAt = null)
    {
        EnsureValidDifficulty(difficulty);
        EnsureValidModality(recommendedModality);

        Difficulty = difficulty;
        RecommendedModality = recommendedModality;
        UpdatedAt = NormalizeUtc(updatedAt ?? DateTime.UtcNow);
    }

    public static string NormalizeElectiveKey(string? electiveKey)
    {
        if (string.IsNullOrWhiteSpace(electiveKey))
        {
            throw new DomainException("La clave de la materia electiva es obligatoria.");
        }

        var normalized = electiveKey.Trim().ToLowerInvariant();
        if (normalized.Length > MaxElectiveKeyLength)
        {
            throw new DomainException(
                $"La clave de la materia electiva no puede superar los {MaxElectiveKeyLength} caracteres.");
        }

        return normalized;
    }

    private static void EnsureValidDifficulty(int difficulty)
    {
        if (difficulty is < MinimumDifficulty or > MaximumDifficulty)
        {
            throw new DomainException(
                $"La dificultad debe ser un número entero entre {MinimumDifficulty} (Fácil) y {MaximumDifficulty} (Difícil).");
        }
    }

    private static void EnsureValidModality(RecommendedModality modality)
    {
        if (!Enum.IsDefined(typeof(RecommendedModality), modality))
        {
            throw new DomainException("La modalidad recomendada no es válida.");
        }
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
