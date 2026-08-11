namespace VCloud.TenantDbProvisioner.Core;

public class TenantDatabaseResponse
{
    public string TenantId { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string DatabasePrefix { get; set; } = string.Empty;
    public string DatabaseRole { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? FailureReason { get; set; }
}
