namespace FastApi_NetCore.Features.Tenants.Contracts
{
    public interface ITenantDatabaseProvider
    {
        string? GetConnectionString(string tenantId);
        string? GetConnectionStringForCurrentTenant();
        bool HasConnectionString(string tenantId);
    }
}