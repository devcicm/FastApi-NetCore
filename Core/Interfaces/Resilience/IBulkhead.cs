namespace FastApi_NetCore.Core.Interfaces.Resilience
{
    public interface IBulkhead
    {
        string Name { get; }
        int MaxParallelOperations { get; }
        int CurrentParallelOperations { get; }
        BulkheadStatistics Statistics { get; }
        Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default);
        Task ExecuteAsync(Func<Task> action, CancellationToken cancellationToken = default);
    }

    public readonly struct BulkheadStatistics
    {
        public long TotalExecutions { get; init; }
        public long TotalRejected { get; init; }
        public int CurrentQueueDepth { get; init; }
        public double RejectionRate { get; init; }
    }
}
