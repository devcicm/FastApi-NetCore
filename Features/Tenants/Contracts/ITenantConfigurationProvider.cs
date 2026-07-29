using FastApi_NetCore.Features.Tenants.Models;

namespace FastApi_NetCore.Features.Tenants.Contracts
{
    public interface ITenantConfigurationProvider
    {
        Tenant? GetTenantConfig(string tenantId);
        IReadOnlyDictionary<string, Tenant> GetAllTenants();
        bool TenantExists(string tenantId);
        bool IsEnabled { get; }
        string DefaultTenantId { get; }
    }
}