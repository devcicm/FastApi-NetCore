using FastApi_NetCore.Core.Interfaces.Resilience;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Contracts.Resilience
{
    public class RetryPolicy : IRetryPolicy
    {
        private readonly int _maxRetryAttempts;
        private readonly Func<int, TimeSpan>? _backoffStrategy;
        private long _totalRetries;
        private long _totalSuccesses;
        private long _totalFailures;
        private readonly ConcurrentQueue<int> _retryCounts = new();

        public string Name { get; }

        public RetryPolicy(string name, int maxRetryAttempts = 3, Func<int, TimeSpan>? backoffStrategy = null)
        {
            Name = name;
            _maxRetryAttempts = maxRetryAttempts;
            _backoffStrategy = backoffStrategy ?? (attempt => TimeSpan.FromMilliseconds(Math.Pow(2, attempt) * 100));
        }

        public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
        {
            var retryCount = 0;
            Exception? lastException = null;

            while (retryCount <= _maxRetryAttempts)
            {
                try
                {
                    var result = await action().ConfigureAwait(false);
                    if (retryCount > 0)
                    {
                        Interlocked.Increment(ref _totalRetries);
                        _retryCounts.Enqueue(retryCount);
                    }
                    Interlocked.Increment(ref _totalSuccesses);
                    return result;
                }
                catch (Exception ex) when (ex is not OperationCanceledException && retryCount < _maxRetryAttempts)
                {
                    retryCount++;
                    lastException = ex;

                    if (retryCount <= _maxRetryAttempts)
                    {
                        var delay = _backoffStrategy!(retryCount);
                        await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            Interlocked.Increment(ref _totalFailures);
            throw lastException!;
        }

        public async Task ExecuteAsync(Func<Task> action, CancellationToken cancellationToken = default)
        {
            await ExecuteAsync(async () => { await action().ConfigureAwait(false); return true; }, cancellationToken).ConfigureAwait(false);
        }

        public RetryPolicyStatistics Statistics
        {
            get
            {
                var retryCountSum = 0L;
                var count = 0L;
                while (_retryCounts.TryDequeue(out var rc))
                {
                    retryCountSum += rc;
                    count++;
                }
                for (var i = 0; i < count; i++)
                    _retryCounts.Enqueue((int)(retryCountSum / count));

                return new RetryPolicyStatistics
                {
                    TotalRetries = Interlocked.Read(ref _totalRetries),
                    TotalSuccesses = Interlocked.Read(ref _totalSuccesses),
                    TotalFailures = Interlocked.Read(ref _totalFailures),
                    MaxRetryAttempts = _maxRetryAttempts,
                    AverageRetryCount = count == 0 ? 0 : (double)retryCountSum / count
                };
            }
        }
    }
}
