using FastApi_NetCore.Core.Interfaces.Observability;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Contracts.Observability
{
    public class CorrelationIdAccessor : ICorrelationIdAccessor
    {
        private static readonly AsyncLocal<string?> _correlationId = new();
        private readonly ConcurrentDictionary<string, int> _counter = new();
        private readonly string _prefix;

        public CorrelationIdAccessor(string prefix = "corr_")
        {
            _prefix = prefix;
        }

        public string? CurrentCorrelationId => _correlationId.Value;

        public string GetOrCreateCorrelationId()
        {
            var current = _correlationId.Value;
            if (!string.IsNullOrEmpty(current))
                return current;

            var newId = GenerateCorrelationId();
            _correlationId.Value = newId;
            return newId;
        }

        public void SetCorrelationId(string correlationId)
        {
            _correlationId.Value = correlationId;
        }

        public void Clear()
        {
            _correlationId.Value = null;
        }

        private string GenerateCorrelationId()
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var counter = _counter.AddOrUpdate(_prefix, 1, (_, v) => v + 1);
            return $"{_prefix}{timestamp}_{counter}";
        }
    }

    public class NullCorrelationIdAccessor : ICorrelationIdAccessor
    {
        public string? CurrentCorrelationId => null;
        public string GetOrCreateCorrelationId() => Guid.NewGuid().ToString("N");
        public void SetCorrelationId(string correlationId) { }
        public void Clear() { }
    }
}
