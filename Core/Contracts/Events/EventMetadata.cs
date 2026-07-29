using FastApi_NetCore.Core.Interfaces.Events;

namespace FastApi_NetCore.Core.Contracts.Events
{
    public class EventMetadata : IEventMetadata
    {
        public string? TraceId { get; init; }
        public string? CorrelationId { get; init; }
        public string? OperationId { get; init; }
        public DateTimeOffset OccurredAt { get; init; }
        public IReadOnlyDictionary<string, string> AdditionalHeaders { get; init; } = EmptyDictionary;

        private static readonly Dictionary<string, string> EmptyDictionary = new();

        public static EventMetadata Create(string? correlationId = null, string? traceId = null, string? operationId = null)
            => new()
            {
                CorrelationId = correlationId,
                TraceId = traceId,
                OperationId = operationId ?? Guid.NewGuid().ToString("N"),
                OccurredAt = DateTimeOffset.UtcNow,
                AdditionalHeaders = EmptyDictionary
            };
    }

    public abstract class EventBase : IEvent
    {
        public Guid EventId { get; }
        public DateTime Timestamp { get; }
        public string EventName { get; }
        public string Source { get; }
        public string Version { get; }
        public IEventMetadata Metadata { get; protected set; }

        protected EventBase(string source = "FastApi.NetCore", string? eventName = null)
        {
            EventId = Guid.NewGuid();
            Timestamp = DateTime.UtcNow;
            EventName = eventName ?? GetType().Name;
            Source = source;
            Version = "1.0";
            Metadata = EventMetadata.Create();
        }

        protected EventBase(IEventMetadata metadata, string source = "FastApi.NetCore", string? eventName = null)
        {
            EventId = Guid.NewGuid();
            Timestamp = DateTime.UtcNow;
            EventName = eventName ?? GetType().Name;
            Source = source;
            Version = "1.0";
            Metadata = metadata;
        }
    }
}
