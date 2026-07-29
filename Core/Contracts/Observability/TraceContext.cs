using FastApi_NetCore.Core.Interfaces.Observability;

namespace FastApi_NetCore.Core.Contracts.Observability
{
    public class TraceContext : ITraceContext
    {
        private readonly Dictionary<string, object> _tags = new();
        private readonly List<ITraceEvent> _events = new();
        private readonly object _lock = new();
        private TraceStatus _status = TraceStatus.Running;

        public string TraceId { get; }
        public string SpanId { get; }
        public string? ParentTraceId { get; }
        public string OperationName { get; }
        public DateTimeOffset StartTime { get; }
        public TraceStatus Status => _status;
        public IReadOnlyDictionary<string, object> Tags => _tags;
        public IReadOnlyList<ITraceEvent> Events => _events;

        public TraceContext(string traceId, string? parentTraceId, string operationName)
        {
            TraceId = traceId;
            SpanId = GenerateSpanId();
            ParentTraceId = parentTraceId;
            OperationName = operationName;
            StartTime = DateTimeOffset.UtcNow;
        }

        public void SetTag(string key, object value)
        {
            lock (_lock)
            {
                _tags[key] = value;
            }
        }

        public void AddEvent(ITraceEvent traceEvent)
        {
            lock (_lock)
            {
                _events.Add(traceEvent);
            }
        }

        public void SetStatus(TraceStatus status, string? message = null)
        {
            lock (_lock)
            {
                _status = status;
                if (message != null)
                {
                    _tags["status_message"] = message;
                }
            }
        }

        private static string GenerateSpanId()
        {
            var bytes = new byte[8];
            System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
            return Convert.ToHexString(bytes)[..16].ToLowerInvariant();
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
