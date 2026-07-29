namespace FastApi_NetCore.Core.Interfaces.Observability
{
    public interface ITracer
    {
        ITraceContext StartTrace(string operationName, string? parentTraceId = null, IReadOnlyDictionary<string, object>? tags = null);
        Task<ITraceContext> TraceOperationAsync(string operationName, Func<Task> operation, CancellationToken cancellationToken = default);
        Task<T> TraceOperationAsync<T>(string operationName, Func<Task<T>> operation, CancellationToken cancellationToken = default);
        void AddTraceExporter(ITraceExporter exporter);
        TraceStatistics GetStatistics();
    }

    public interface ITraceExporter
    {
        string Name { get; }
        Task ExportAsync(ITraceContext traceContext, CancellationToken cancellationToken = default);
        Task ExportBatchAsync(IEnumerable<ITraceContext> traceContexts, CancellationToken cancellationToken = default);
    }

    public readonly struct TraceStatistics
    {
        public int ActiveTraces { get; init; }
        public long TotalTracesStarted { get; init; }
        public long TotalTracesCompleted { get; init; }
        public long TotalTracesFailed { get; init; }
        public long TotalTracesCancelled { get; init; }
    }
}
