namespace FastApi_NetCore.Core.Interfaces.Events
{
    public interface IEvent
    {
        Guid EventId { get; }
        DateTime Timestamp { get; }
        string EventName { get; }
        string Source { get; }
        string Version { get; }
        IEventMetadata Metadata { get; }
    }

    public interface IEventMetadata
    {
        string? TraceId { get; }
        string? CorrelationId { get; }
        string? OperationId { get; }
        DateTimeOffset OccurredAt { get; }
        IReadOnlyDictionary<string, string> AdditionalHeaders { get; }
    }
}
