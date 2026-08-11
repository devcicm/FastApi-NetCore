namespace VCloud.TenantDbProvisioner.Core;

public class TenantDatabaseSummary
{
    public string TenantId { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string DatabasePrefix { get; set; } = string.Empty;
    public string DatabaseRole { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? DatabaseId { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? ReadyAt { get; set; }
}
