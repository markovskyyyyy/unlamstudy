using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class AuthChallengeRepository : IAuthChallengeRepository
{
    private readonly ApplicationDbContext _context;

    public AuthChallengeRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task AddAsync(AuthChallenge challenge, CancellationToken cancellationToken = default) =>
        await _context.AuthChallenges.AddAsync(challenge, cancellationToken);

    public Task<AuthChallenge?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        _context.AuthChallenges.FirstOrDefaultAsync(challenge => challenge.Id == id, cancellationToken);

    public async Task<AuthChallenge?> GetByIdForUpdateAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        EnsureTransaction();

        return await _context.AuthChallenges
            .FromSqlInterpolated(
                $"SELECT * FROM \"AuthChallenges\" WHERE \"Id\" = {id} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task LockOtpQuotaAsync(
        string email,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        EnsureTransaction();

        // Un orden determinístico evita interbloqueos entre solicitudes concurrentes.
        var keys = new List<string> { $"otp-email:{email.Trim().ToLowerInvariant()}" };
        if (!string.IsNullOrWhiteSpace(ipAddress))
        {
            keys.Add($"otp-ip:{ipAddress.Trim()}");
        }

        foreach (var key in keys.Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal))
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                cancellationToken);
        }
    }

    private void EnsureTransaction()
    {
        if (_context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "La operación requiere una transacción activa de la unidad de trabajo.");
        }
    }

    public async Task AddRequestLogAsync(OtpRequestLog log, CancellationToken cancellationToken = default) =>
        await _context.OtpRequestLogs.AddAsync(log, cancellationToken);

    public Task<int> CountRequestsByEmailSinceAsync(
        string email,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default) =>
        _context.OtpRequestLogs
            .AsNoTracking()
            .CountAsync(log => log.Email == email && log.CreatedAt >= sinceUtc, cancellationToken);

    public Task<int> CountRequestsByIpSinceAsync(
        string ipAddress,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default) =>
        _context.OtpRequestLogs
            .AsNoTracking()
            .CountAsync(
                log => log.IpAddress == ipAddress && log.CreatedAt >= sinceUtc,
                cancellationToken);

    public Task<int> DeleteExpiredAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default) =>
        _context.AuthChallenges
            .Where(challenge => challenge.ExpiresAt < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);

    public Task<int> DeleteRequestLogsBeforeAsync(
        DateTime cutoffUtc,
        CancellationToken cancellationToken = default) =>
        _context.OtpRequestLogs
            .Where(log => log.CreatedAt < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
}
