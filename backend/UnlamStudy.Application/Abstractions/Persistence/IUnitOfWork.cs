namespace UnlamStudy.Application.Abstractions.Persistence;

/// <summary>Agrupa operaciones persistentes de forma atómica.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Ejecuta <paramref name="operation"/> y confirma sus cambios dentro de una transacción.
    /// Si se detecta una escritura concurrente sobre una entidad con token de concurrencia,
    /// la implementación revierte y notifica mediante una excepción de conflicto de dominio.
    /// </summary>
    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default);
}
