namespace FastApi_NetCore.Core.Contracts.Data
{
    public struct DbConnectionStatistics
    {
        public long TotalAcquisitions { get; init; }
        public long TotalReleases { get; init; }
        public long CurrentPooledConnections { get; init; }
        public long TotalConnectionErrors { get; init; }
        public long TotalCommandExecutions { get; init; }
        public double AverageConnectionWaitTimeMs { get; init; }
        public double AverageCommandExecutionTimeMs { get; init; }
        public DateTime LastAcquisitionTime { get; init; }
        public DateTime LastReleaseTime { get; init; }
    }
}
