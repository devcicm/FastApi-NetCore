namespace FastApi_NetCore.Core.Interfaces.Resilience
{
    public interface IRetryPolicy
    {
        string Name { get; }
        RetryPolicyStatistics Statistics { get; }
        Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default);
        Task ExecuteAsync(Func<Task> action, CancellationToken cancellationToken = default);
    }

    public readonly struct RetryPolicyStatistics
    {
        public long TotalRetries { get; init; }
        public long TotalSuccesses { get; init; }
        public long TotalFailures { get; init; }
        public int MaxRetryAttempts { get; init; }
        public double AverageRetryCount { get; init; }
    }
}
