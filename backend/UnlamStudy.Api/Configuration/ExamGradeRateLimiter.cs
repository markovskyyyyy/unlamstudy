using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;

namespace UnlamStudy.Api.Configuration;

/// <summary>
/// Política para la corrección anónima de exámenes: ventana fija por IP y un tope de
/// concurrencia por IP para que un cliente no monopolice CPU/DB con correcciones simultáneas.
/// </summary>
public static class ExamGradeRateLimiter
{
    public const string PolicyName = "exam-grade";
    public const int PermitLimitPerIp = 30;
    public const int MaxConcurrentPerIp = 2;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static RateLimitPartition<string> CreatePartition(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

        return RateLimitPartition.Get(
            partitionKey,
            _ => RateLimiter.CreateChained(
                new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PermitLimitPerIp,
                    Window = Window,
                    QueueLimit = 0,
                    AutoReplenishment = true
                }),
                new ConcurrencyLimiter(new ConcurrencyLimiterOptions
                {
                    PermitLimit = MaxConcurrentPerIp,
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                })));
    }
}
