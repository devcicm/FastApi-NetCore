using FastApi_NetCore.Core.Interfaces.Resilience;
using System.Collections.Concurrent;
using System.Threading;

namespace FastApi_NetCore.Core.Contracts.Resilience
{
    public class Bulkhead : IBulkhead, IDisposable
    {
        private readonly SemaphoreSlim _semaphore;
        private readonly int _maxQueueSize;
        private readonly ConcurrentQueue<int> _queueDepthHistory = new();
        private long _totalExecutions;
        private long _totalRejected;
        private int _currentInUse;

        public string Name { get; }
        public int MaxParallelOperations { get; }
        public int CurrentParallelOperations => _currentInUse;

        public Bulkhead(string name, int maxParallelOperations, int maxQueueSize = 0)
        {
            Name = name;
            MaxParallelOperations = maxParallelOperations;
            _maxQueueSize = maxQueueSize;
            _semaphore = new SemaphoreSlim(maxParallelOperations, maxParallelOperations);
        }

        public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
        {
            if (!await _semaphore.WaitAsync(0, cancellationToken).ConfigureAwait(false))
            {
                if (_maxQueueSize > 0)
                {
                    Interlocked.Increment(ref _totalRejected);
                    throw new BulkheadRejectedException(Name);
                }

                await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            Interlocked.Increment(ref _currentInUse);
            Interlocked.Increment(ref _totalExecutions);

            try
            {
                return await action().ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _currentInUse);
                _semaphore.Release();
            }
        }

        public async Task ExecuteAsync(Func<Task> action, CancellationToken cancellationToken = default)
        {
            await ExecuteAsync(async () => { await action().ConfigureAwait(false); return true; }, cancellationToken).ConfigureAwait(false);
        }

        public BulkheadStatistics Statistics => new()
        {
            TotalExecutions = Interlocked.Read(ref _totalExecutions),
            TotalRejected = Interlocked.Read(ref _totalRejected),
            CurrentQueueDepth = _maxQueueSize > 0 ? _maxQueueSize - _semaphore.CurrentCount : 0,
            RejectionRate = Interlocked.Read(ref _totalExecutions) == 0
                ? 0
                : (double)Interlocked.Read(ref _totalRejected) / Interlocked.Read(ref _totalExecutions)
        };

        public void Dispose()
        {
            _semaphore.Dispose();
        }
    }

    public class BulkheadRejectedException : Exception
    {
        public string BulkheadName { get; }

        public BulkheadRejectedException(string name)
            : base($"Bulkhead '{name}' rejected execution due to queue overflow")
        {
            BulkheadName = name;
        }
    }
}
