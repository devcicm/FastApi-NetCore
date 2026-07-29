using FastApi_NetCore.Features.Tenants.Models;

namespace FastApi_NetCore.Features.Tenants.Contracts
{
    public interface ITenantContext
    {
        Tenant? CurrentTenant { get; }
        string? CurrentTenantId { get; }
        bool IsMultiTenantEnabled { get; }
        void SetTenant(Tenant tenant);
        void Clear();
    }
}
