namespace FastApi_NetCore.Core.Interfaces.Resilience
{
    public interface ICircuitBreaker
    {
        CircuitBreakerState State { get; }
        string Name { get; }
        CircuitBreakerStatistics Statistics { get; }
        Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default);
        Task ExecuteAsync(Func<Task> action, CancellationToken cancellationToken = default);
    }

    public enum CircuitBreakerState
    {
        Closed,
        Open,
        HalfOpen
    }

    public readonly struct CircuitBreakerStatistics
    {
        public long TotalSuccesses { get; init; }
        public long TotalFailures { get; init; }
        public int ConsecutiveSuccesses { get; init; }
        public int ConsecutiveFailures { get; init; }
        public DateTimeOffset? LastFailureTime { get; init; }
        public DateTimeOffset? LastSuccessTime { get; init; }
        public double FailureRate { get; init; }
    }
}
