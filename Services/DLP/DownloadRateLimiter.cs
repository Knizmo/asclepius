using System.Threading.RateLimiting;

namespace Asclepius.Services.DLP;

/// <summary>Decides if a user may export now. Counters are in memory, so they restart with the app.</summary>
public sealed class DownloadRateLimiter : IDisposable
{
    public const int MaxPatients = 100;       // in one export
    public const int MaxExportsPerHour = 5;   // for one user

    private readonly PartitionedRateLimiter<Guid> _perUser = PartitionedRateLimiter.Create<Guid, Guid>(
        userId => RateLimitPartition.GetFixedWindowLimiter(userId, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = MaxExportsPerHour,
            Window = TimeSpan.FromHours(1)
        }));

    public bool Allow(Guid userId, int count) =>
        count <= MaxPatients && _perUser.AttemptAcquire(userId).IsAcquired;

    public void Dispose() => _perUser.Dispose();
}
