namespace FastApi_NetCore.Tests.StressTestClient.Core;

public sealed class TokenBucketRateLimiter : IDisposable
{
    private readonly SemaphoreSlim _semaphore;
    private readonly int _maxTokens;
    private readonly double _refillRatePerNanosecond;
    private int _availableTokens;
    private long _lastRefillTimestamp;
    private long _totalTokensConsumed;
    private bool _disposed;

    public int TargetRps { get; }
    public double ActualRps { get; private set; }

    public TokenBucketRateLimiter(int targetRps, int clientCount = 1)
    {
        TargetRps = targetRps;
        _maxTokens = Math.Min(targetRps * clientCount, 10000);
        _availableTokens = _maxTokens;
        _refillRatePerNanosecond = (double)targetRps / 1_000_000_000.0;
        _lastRefillTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        _semaphore = new SemaphoreSlim(_maxTokens, _maxTokens);
    }

    public async Task WaitAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TokenBucketRateLimiter));

        RefillTokens();

        if (_availableTokens > 0)
        {
            if (_semaphore.Wait(0, cancellationToken))
            {
                _availableTokens--;
                Interlocked.Increment(ref _totalTokensConsumed);
                return;
            }
        }

        var estimatedWaitNanoseconds = (long)((_maxTokens - _availableTokens) / _refillRatePerNanosecond);
        var estimatedWaitMilliseconds = Math.Max(1, (int)(estimatedWaitNanoseconds / 1_000_000));

        await _semaphore.WaitAsync(estimatedWaitMilliseconds, cancellationToken);

        RefillTokens();

        if (_semaphore.Wait(0, cancellationToken))
        {
            _availableTokens--;
            Interlocked.Increment(ref _totalTokensConsumed);
        }
    }

    private void RefillTokens()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var elapsedNanoseconds = (now - _lastRefillTimestamp) * (1_000_000_000.0 / System.Diagnostics.Stopwatch.Frequency);
        var tokensToAdd = elapsedNanoseconds * _refillRatePerNanosecond;

        if (tokensToAdd >= 1)
        {
            var newTokens = (int)tokensToAdd;
            _availableTokens = Math.Min(_maxTokens, _availableTokens + newTokens);
            _lastRefillTimestamp = now;
        }
    }

    public void UpdateActualRps(long totalRequests, TimeSpan elapsed)
    {
        if (elapsed.TotalSeconds > 0)
        {
            ActualRps = totalRequests / elapsed.TotalSeconds;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _semaphore.Dispose();
    }
}
