namespace VCloud.TenantDbProvisioner.Core;

public class CreateTenantDatabaseRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string? ResourceKey { get; set; }
    public string DatabaseRole { get; set; } = "DB_OWNER";
    public int? InitialDataSizeMb { get; set; }
    public int? InitialLogSizeMb { get; set; }
}
