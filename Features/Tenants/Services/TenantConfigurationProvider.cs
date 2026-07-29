using FastApi_NetCore.Features.Tenants.Configuration;
using FastApi_NetCore.Features.Tenants.Contracts;
using FastApi_NetCore.Features.Tenants.Models;
using Tenant = FastApi_NetCore.Features.Tenants.Models.Tenant;

namespace FastApi_NetCore.Features.Tenants.Services
{
    public class TenantConfigurationProvider : ITenantConfigurationProvider
    {
        private readonly TenantConfigurationLoader _loader;
        private Dictionary<string, Tenant>? _tenants;

        public TenantConfigurationProvider(TenantConfigurationLoader loader)
        {
            _loader = loader;
        }

        public bool IsEnabled => _loader.IsEnabled;
        public string DefaultTenantId => _loader.DefaultTenantId;

        public Tenant? GetTenantConfig(string tenantId)
        {
            EnsureTenantsLoaded();
            return _tenants?.GetValueOrDefault(tenantId);
        }

        public IReadOnlyDictionary<string, Tenant> GetAllTenants()
        {
            EnsureTenantsLoaded();
            return _tenants ?? new Dictionary<string, Tenant>();
        }

        public bool TenantExists(string tenantId)
        {
            EnsureTenantsLoaded();
            return _tenants?.ContainsKey(tenantId) ?? false;
        }

        private void EnsureTenantsLoaded()
        {
            if (_tenants == null)
            {
                _tenants = _loader.Tenants;
            }
        }
    }
}