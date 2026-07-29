namespace FastApi_NetCore.Tests.StressTestClient.Models;

public sealed class StressTestConfig
{
    public int TargetRps { get; set; } = 1000;
    public int DurationSeconds { get; set; } = 60;
    public string BaseUrl { get; set; } = "http://localhost:15100";
    public string TenantId { get; set; } = "tenant_001";
    public string? JsonOutputPath { get; set; }
    public int WarmupRps { get; set; } = 0;
    public int WarmupDurationSeconds { get; set; } = 5;
    public int ClientCount { get; set; } = 64;
    public int BatchSize { get; set; } = 1;
    public bool BurstMode { get; set; } = false;
    public int BurstIntervalMs { get; set; } = 100;
    public int BurstSize { get; set; } = 100;
    public bool Insecure { get; set; } = false;
    public string Email { get; set; } = "admin@cpanel.local";
    public string Password { get; set; } = "admin123";
    public bool QuietMode { get; set; } = false;

    public string IngestUrl => $"{BaseUrl}/cpanel/api/ingest/{TenantId}";
    public string LoginUrl => $"{BaseUrl}/cpanel/api/auth/login";

    public void Validate()
    {
        if (TargetRps <= 0) throw new ArgumentException("TargetRps must be positive");
        if (DurationSeconds <= 0) throw new ArgumentException("DurationSeconds must be positive");
        if (string.IsNullOrWhiteSpace(BaseUrl)) throw new ArgumentException("BaseUrl is required");
        if (string.IsNullOrWhiteSpace(TenantId)) throw new ArgumentException("TenantId is required");
        if (ClientCount <= 0) throw new ArgumentException("ClientCount must be positive");
        if (BatchSize <= 0) throw new ArgumentException("BatchSize must be positive");
    }
}
