namespace FastApi_NetCore.Tests.StressTestClient.Core;

public sealed class BurstMode : IDisposable
{
    private readonly int _burstSize;
    private readonly int _burstIntervalMs;
    private readonly SemaphoreSlim _burstGate;
    private readonly Timer _burstTimer;
    private volatile bool _disposed;

    public BurstMode(int burstSize, int burstIntervalMs)
    {
        _burstSize = burstSize;
        _burstIntervalMs = burstIntervalMs;
        _burstGate = new SemaphoreSlim(burstSize, burstSize);
        _burstTimer = new Timer(ReleaseBurst, null, burstIntervalMs, burstIntervalMs);
    }

    private void ReleaseBurst(object? state)
    {
        var toRelease = _burstSize - _burstGate.CurrentCount;
        if (toRelease > 0)
        {
            _burstGate.Release(toRelease);
        }
    }

    public async Task WaitForBurstSlotAsync(CancellationToken cancellationToken = default)
    {
        await _burstGate.WaitAsync(cancellationToken);
    }

    public void ReleaseSlot()
    {
        _burstGate.Release();
    }

    public int PendingSlots => _burstGate.CurrentCount;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _burstTimer.Dispose();
        _burstGate.Dispose();
    }
}
