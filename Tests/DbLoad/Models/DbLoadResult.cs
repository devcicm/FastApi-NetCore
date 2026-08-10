namespace FastApi_NetCore.Tests.DbLoad.Models
{
    public sealed class DbLoadResult
    {
        public long TotalOperations { get; set; }
        public long SuccessfulOperations { get; set; }
        public long FailedOperations { get; set; }
        public double MeanLatencyMs { get; set; }
        public double P50LatencyMs { get; set; }
        public double P95LatencyMs { get; set; }
        public double P99LatencyMs { get; set; }
        public Core.Contracts.Data.DbConnectionStatistics PoolStats { get; set; }
        public long DurationMs { get; set; }
    }
}
