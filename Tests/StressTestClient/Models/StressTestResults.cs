using System.Text.Json.Serialization;

namespace FastApi_NetCore.Tests.StressTestClient.Models;

public sealed class StressTestResults
{
    [JsonPropertyName("testId")]
    public string TestId { get; init; } = string.Empty;

    [JsonPropertyName("startTime")]
    public DateTime StartTime { get; init; }

    [JsonPropertyName("endTime")]
    public DateTime EndTime { get; init; }

    [JsonPropertyName("durationSeconds")]
    public double DurationSeconds { get; init; }

    [JsonPropertyName("configuration")]
    public ResultsConfiguration Configuration { get; init; } = new();

    [JsonPropertyName("results")]
    public ResultsData Results { get; init; } = new();
}

public sealed class ResultsConfiguration
{
    [JsonPropertyName("targetRps")]
    public int TargetRps { get; init; }

    [JsonPropertyName("actualRps")]
    public double ActualRps { get; init; }

    [JsonPropertyName("warmupRps")]
    public int WarmupRps { get; init; }

    [JsonPropertyName("clients")]
    public int Clients { get; init; }

    [JsonPropertyName("batchSize")]
    public int BatchSize { get; init; }

    [JsonPropertyName("tenantId")]
    public string TenantId { get; init; } = string.Empty;

    [JsonPropertyName("burstMode")]
    public bool BurstMode { get; init; }

    [JsonPropertyName("burstSize")]
    public int BurstSize { get; init; }

    [JsonPropertyName("burstIntervalMs")]
    public int BurstIntervalMs { get; init; }
}

public sealed class ResultsData
{
    [JsonPropertyName("totalRequests")]
    public long TotalRequests { get; init; }

    [JsonPropertyName("successfulRequests")]
    public long SuccessfulRequests { get; init; }

    [JsonPropertyName("failedRequests")]
    public long FailedRequests { get; init; }

    [JsonPropertyName("errorRate")]
    public double ErrorRate { get; init; }

    [JsonPropertyName("latencyMs")]
    public LatencyResults Latency { get; init; } = new();

    [JsonPropertyName("requestsPerSecond")]
    public RpsResults Rps { get; init; } = new();
}

public sealed class LatencyResults
{
    [JsonPropertyName("min")]
    public double Min { get; init; }

    [JsonPropertyName("max")]
    public double Max { get; init; }

    [JsonPropertyName("mean")]
    public double Mean { get; init; }

    [JsonPropertyName("p50")]
    public double P50 { get; init; }

    [JsonPropertyName("p75")]
    public double P75 { get; init; }

    [JsonPropertyName("p90")]
    public double P90 { get; init; }

    [JsonPropertyName("p95")]
    public double P95 { get; init; }

    [JsonPropertyName("p99")]
    public double P99 { get; init; }

    [JsonPropertyName("p99.9")]
    public double P999 { get; init; }
}

public sealed class RpsResults
{
    [JsonPropertyName("min")]
    public double Min { get; init; }

    [JsonPropertyName("max")]
    public double Max { get; init; }

    [JsonPropertyName("avg")]
    public double Avg { get; init; }
}
