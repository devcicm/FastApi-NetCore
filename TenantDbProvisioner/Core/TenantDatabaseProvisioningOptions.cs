namespace VCloud.TenantDbProvisioner.Core;

public class TenantDatabaseProvisioningOptions
{
    public bool Enabled { get; set; } = false;
    public string MetadataDatabase { get; set; } = "vcloud_gateway";
    public string DatabasePrefix { get; set; } = "vct";
    public int InitialDataSizeMb { get; set; } = 64;
    public int InitialLogSizeMb { get; set; } = 32;
    public int FileGrowthMb { get; set; } = 64;
    public int MaxDataSizeMb { get; set; } = 1024;
    public int MaxLogSizeMb { get; set; } = 512;
    public List<string> AllowedCallerIps { get; set; } = new() { "127.0.0.1", "::1" };
}
