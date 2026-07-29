using FastApi_NetCore.Core.Interfaces.Observability;

namespace FastApi_NetCore.Core.Contracts.Observability
{
    public class OperationContext : IOperationContext
    {
        private readonly Dictionary<string, object> _properties = new();
        private readonly string _operationId;
        private readonly ICorrelationIdAccessor _correlationIdAccessor;
        private readonly ITracer _tracer;

        public string OperationId => _operationId;
        public string? CorrelationId => _correlationIdAccessor.CurrentCorrelationId;
        public string? TraceId { get; }
        public DateTimeOffset StartedAt { get; }
        public IReadOnlyDictionary<string, object> Properties => _properties;

        public OperationContext(ICorrelationIdAccessor correlationIdAccessor, ITracer tracer, string? traceId = null)
        {
            _correlationIdAccessor = correlationIdAccessor;
            _tracer = tracer;
            _operationId = Guid.NewGuid().ToString("N");
            TraceId = traceId;
            StartedAt = DateTimeOffset.UtcNow;
        }

        public void SetProperty(string key, object value)
        {
            lock (_properties)
            {
                _properties[key] = value;
            }
        }

        public bool TryGetProperty(string key, out object? value)
        {
            lock (_properties)
            {
                return _properties.TryGetValue(key, out value);
            }
        }

        public IDisposable Scoped()
            => new OperationContextScope(this);
    }

    public class NullOperationContext : IOperationContext
    {
        public string OperationId => Guid.NewGuid().ToString("N");
        public string? CorrelationId => null;
        public string? TraceId => null;
        public DateTimeOffset StartedAt => DateTimeOffset.UtcNow;
        public IReadOnlyDictionary<string, object> Properties => EmptyDictionary;
        private static readonly Dictionary<string, object> EmptyDictionary = new();

        public void SetProperty(string key, object value) { }
        public bool TryGetProperty(string key, out object? value) { value = null; return false; }
        public IDisposable Scoped() => NullDisposable.Instance;

        private class NullDisposable : IDisposable
        {
            public static readonly NullDisposable Instance = new();
            public void Dispose() { }
        }
    }

    internal class OperationContextScope : IDisposable
    {
        private readonly OperationContext _context;

        public OperationContextScope(OperationContext context)
        {
            _context = context;
        }

        public void Dispose()
        {
            _context.SetProperty("completed_at", DateTimeOffset.UtcNow);
        }
    }
}
