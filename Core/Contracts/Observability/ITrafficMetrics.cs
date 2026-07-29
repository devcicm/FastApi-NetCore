namespace FastApi_NetCore.Core.Contracts.Observability
{
    public interface ITrafficMetrics
    {
        void RecordRequest(string endpoint, string? tenantId, int bytesIn, int bytesOut, double latencyMs, bool isError = false);
        void IncrementCounter(string name, long value = 1);
        void RecordHistogram(string name, double value);
        TrafficMetricsSnapshot GetSnapshot();
        void Reset();
    }

    public readonly struct TrafficMetricsSnapshot
    {
        public DateTime Timestamp { get; init; }
        public long TotalRequests { get; init; }
        public long RequestsPerSecond { get; init; }
        public double AverageLatencyMs { get; init; }
        public double P50LatencyMs { get; init; }
        public double P95LatencyMs { get; init; }
        public double P99LatencyMs { get; init; }
        public long TotalBytesIn { get; init; }
        public long TotalBytesOut { get; init; }
        public double ErrorRate { get; init; }
        public long TotalErrors { get; init; }
        public Dictionary<string, long> RequestsByEndpoint { get; init; }
        public Dictionary<string, long> RequestsByTenant { get; init; }
        public Dictionary<string, long> BytesByEndpoint { get; init; }
    }
}
