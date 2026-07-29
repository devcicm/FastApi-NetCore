using FastApi_NetCore.Features.Tenants.Contracts;

namespace FastApi_NetCore.Features.Tenants.Models
{
    public class TenantContext : ITenantContext
    {
        private static readonly AsyncLocal<TenantContextHolder> _currentTenant = new();

        public Tenant? CurrentTenant => _currentTenant.Value?.Tenant;
        public string? CurrentTenantId => _currentTenant.Value?.Tenant?.Id;
        public bool IsMultiTenantEnabled { get; }

        public TenantContext(bool isMultiTenantEnabled)
        {
            IsMultiTenantEnabled = isMultiTenantEnabled;
        }

        public void SetTenant(Tenant tenant)
        {
            _currentTenant.Value = new TenantContextHolder { Tenant = tenant };
        }

        public void Clear()
        {
            _currentTenant.Value = null;
        }

        private class TenantContextHolder
        {
            public Tenant? Tenant { get; set; }
        }
    }

    public class NullTenantContext : ITenantContext
    {
        public Tenant? CurrentTenant => null;
        public string? CurrentTenantId => null;
        public bool IsMultiTenantEnabled => false;

        public void SetTenant(Tenant tenant)
        {
        }

        public void Clear()
        {
        }
    }
}