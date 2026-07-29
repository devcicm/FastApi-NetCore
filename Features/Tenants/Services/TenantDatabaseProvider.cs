using FastApi_NetCore.Features.Tenants.Contracts;

namespace FastApi_NetCore.Features.Tenants.Services
{
    public class TenantDatabaseProvider : ITenantDatabaseProvider
    {
        private readonly ITenantConfigurationProvider _configProvider;
        private readonly ITenantContext _tenantContext;

        public TenantDatabaseProvider(
            ITenantConfigurationProvider configProvider,
            ITenantContext tenantContext)
        {
            _configProvider = configProvider;
            _tenantContext = tenantContext;
        }

        public string? GetConnectionString(string tenantId)
        {
            var tenant = _configProvider.GetTenantConfig(tenantId);
            return tenant?.ConnectionString;
        }

        public string? GetConnectionStringForCurrentTenant()
        {
            var tenantId = _tenantContext.CurrentTenantId;
            if (string.IsNullOrEmpty(tenantId))
                return null;

            return GetConnectionString(tenantId);
        }

        public bool HasConnectionString(string tenantId)
        {
            return !string.IsNullOrEmpty(GetConnectionString(tenantId));
        }
    }
}