using System.Net;
using FastApi_NetCore.Features.Tenants.Contracts;
using FastApi_NetCore.Features.Tenants.Configuration;

namespace FastApi_NetCore.Features.Tenants.Services
{
    public class TenantResolver : ITenantResolver
    {
        private readonly ITenantConfigurationProvider _configProvider;
        private readonly List<ITenantStrategy> _strategies = new();

        public IReadOnlyList<ITenantStrategy> Strategies => _strategies.AsReadOnly();

        public TenantResolver(ITenantConfigurationProvider configProvider)
        {
            _configProvider = configProvider;
        }

        public void AddStrategy(ITenantStrategy strategy)
        {
            _strategies.Add(strategy);
            _strategies.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        public TenantResolutionResult Resolve(HttpListenerContext context)
        {
            if (!_configProvider.IsEnabled)
                return TenantResolutionResult.NotEnabled();

            foreach (var strategy in _strategies.Where(s => s.IsEnabled))
            {
                var result = strategy.ResolveAsync(context).GetAwaiter().GetResult();
                if (result.Success && !string.IsNullOrEmpty(result.TenantId))
                {
                    var tenant = _configProvider.GetTenantConfig(result.TenantId);
                    if (tenant != null && tenant.Enabled)
                    {
                        return TenantResolutionResult.Resolved(result.TenantId, tenant);
                    }
                    else if (tenant == null)
                    {
                        return TenantResolutionResult.NotFound($"Tenant '{result.TenantId}' not found");
                    }
                    else
                    {
                        return TenantResolutionResult.Failed($"Tenant '{result.TenantId}' is disabled");
                    }
                }
            }

            if (_configProvider.TenantExists(_configProvider.DefaultTenantId))
            {
                var defaultTenant = _configProvider.GetTenantConfig(_configProvider.DefaultTenantId);
                if (defaultTenant != null)
                    return TenantResolutionResult.Resolved(_configProvider.DefaultTenantId, defaultTenant);
            }

            return TenantResolutionResult.NotFound("No tenant could be resolved from request");
        }
    }
}