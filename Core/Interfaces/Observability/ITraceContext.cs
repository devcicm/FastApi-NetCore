namespace FastApi_NetCore.Core.Interfaces.Observability
{
    public interface ITraceContext : IDisposable
    {
        string TraceId { get; }
        string SpanId { get; }
        string? ParentTraceId { get; }
        string OperationName { get; }
        DateTimeOffset StartTime { get; }
        TraceStatus Status { get; }
        IReadOnlyDictionary<string, object> Tags { get; }
        IReadOnlyList<ITraceEvent> Events { get; }
        void SetTag(string key, object value);
        void AddEvent(ITraceEvent traceEvent);
        void SetStatus(TraceStatus status, string? message = null);
    }

    public interface ITraceEvent
    {
        string Name { get; }
        DateTimeOffset Timestamp { get; }
        IReadOnlyDictionary<string, object> Attributes { get; }
    }

    public enum TraceStatus
    {
        Running,
        Success,
        Error,
        Cancelled
    }
}
