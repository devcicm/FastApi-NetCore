namespace VCloud.TenantDbProvisioner.Core;

public sealed class CreateTenantDatabaseRequest
{
	public string TenantId { get; set; } = string.Empty;

	public string ResourceKey { get; set; } = "primary";

	public string DatabaseRole { get; set; } = "application";
}
