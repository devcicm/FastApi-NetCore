using FastApi_NetCore.Core.Interfaces.Resilience;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Contracts.Resilience
{
    public class CircuitBreaker : ICircuitBreaker, IDisposable
    {
        private readonly object _lock = new();
        private readonly int _failureThreshold;
        private readonly int _successThreshold;
        private readonly TimeSpan _openDuration;
        private readonly ConcurrentQueue<DateTime> _failureTimestamps = new();
        private int _consecutiveFailures;
        private int _consecutiveSuccesses;
        private CircuitBreakerState _state = CircuitBreakerState.Closed;
        private DateTime _openedAt = DateTime.MinValue;
        private long _totalSuccesses;
        private long _totalFailures;
        private DateTimeOffset? _lastFailureTime;
        private DateTimeOffset? _lastSuccessTime;

        public string Name { get; }
        public CircuitBreakerState State => _state;

        public CircuitBreaker(string name, int failureThreshold = 5, int successThreshold = 2, TimeSpan? openDuration = null)
        {
            Name = name;
            _failureThreshold = failureThreshold;
            _successThreshold = successThreshold;
            _openDuration = openDuration ?? TimeSpan.FromSeconds(30);
        }

        public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
        {
            if (!await ValidateAccessAsync().ConfigureAwait(false))
                throw new CircuitBreakerOpenException(Name, _openedAt, _openDuration);

            try
            {
                var result = await action().ConfigureAwait(false);
                OnSuccess();
                return result;
            }
            catch (Exception ex) when (ex is not CircuitBreakerOpenException)
            {
                OnFailure();
                throw;
            }
        }

        public async Task ExecuteAsync(Func<Task> action, CancellationToken cancellationToken = default)
        {
            if (!await ValidateAccessAsync().ConfigureAwait(false))
                throw new CircuitBreakerOpenException(Name, _openedAt, _openDuration);

            try
            {
                await action().ConfigureAwait(false);
                OnSuccess();
            }
            catch (Exception ex) when (ex is not CircuitBreakerOpenException)
            {
                OnFailure();
                throw;
            }
        }

        public CircuitBreakerStatistics Statistics => new()
        {
            TotalSuccesses = Interlocked.Read(ref _totalSuccesses),
            TotalFailures = Interlocked.Read(ref _totalFailures),
            ConsecutiveSuccesses = _consecutiveSuccesses,
            ConsecutiveFailures = _consecutiveFailures,
            LastFailureTime = _lastFailureTime,
            LastSuccessTime = _lastSuccessTime,
            FailureRate = CalculateFailureRate()
        };

        private async Task<bool> ValidateAccessAsync()
        {
            lock (_lock)
            {
                switch (_state)
                {
                    case CircuitBreakerState.Closed:
                        return true;

                    case CircuitBreakerState.Open:
                        if (DateTime.UtcNow >= _openedAt.Add(_openDuration))
                        {
                            _state = CircuitBreakerState.HalfOpen;
                            _consecutiveSuccesses = 0;
                            return true;
                        }
                        return false;

                    case CircuitBreakerState.HalfOpen:
                        return true;

                    default:
                        return false;
                }
            }
        }

        private void OnSuccess()
        {
            lock (_lock)
            {
                Interlocked.Increment(ref _totalSuccesses);
                _lastSuccessTime = DateTimeOffset.UtcNow;
                _consecutiveSuccesses++;
                _consecutiveFailures = 0;

                if (_state == CircuitBreakerState.HalfOpen && _consecutiveSuccesses >= _successThreshold)
                {
                    _state = CircuitBreakerState.Closed;
                }
            }
        }

        private void OnFailure()
        {
            lock (_lock)
            {
                Interlocked.Increment(ref _totalFailures);
                _lastFailureTime = DateTimeOffset.UtcNow;
                _consecutiveFailures++;
                _consecutiveSuccesses = 0;

                if (_state == CircuitBreakerState.HalfOpen)
                {
                    _state = CircuitBreakerState.Open;
                    _openedAt = DateTime.UtcNow;
                }
                else if (_consecutiveFailures >= _failureThreshold)
                {
                    _state = CircuitBreakerState.Open;
                    _openedAt = DateTime.UtcNow;
                }
            }
        }

        private double CalculateFailureRate()
        {
            var total = Interlocked.Read(ref _totalSuccesses) + Interlocked.Read(ref _totalFailures);
            return total == 0 ? 0 : (double)Interlocked.Read(ref _totalFailures) / total;
        }

        public void Dispose() { }
    }

    public class CircuitBreakerOpenException : Exception
    {
        public string CircuitBreakerName { get; }
        public DateTime OpenedAt { get; }
        public TimeSpan OpenDuration { get; }

        public CircuitBreakerOpenException(string name, DateTime openedAt, TimeSpan openDuration)
            : base($"Circuit breaker '{name}' is open. Opened at {openedAt}, will retry after {openDuration}")
        {
            CircuitBreakerName = name;
            OpenedAt = openedAt;
            OpenDuration = openDuration;
        }
    }
}
