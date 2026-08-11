namespace VCloud.TenantDbProvisioner.Core;

public class TenantDatabaseAlreadyExistsException : Exception
{
    public string TenantId { get; }
    public string DatabaseName { get; }

    public TenantDatabaseAlreadyExistsException(string tenantId, string databaseName)
        : base($"Database for tenant '{tenantId}' (database: {databaseName}) already exists.")
    {
        TenantId = tenantId;
        DatabaseName = databaseName;
    }
}
