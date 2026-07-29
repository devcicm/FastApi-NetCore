using System.Net;
using FastApi_NetCore.Features.Tenants.Contracts;
using FastApi_NetCore.Features.Tenants.Configuration;

namespace FastApi_NetCore.Features.Tenants.Services.Strategies
{
    public class HeaderTenantStrategy : ITenantStrategy
    {
        private readonly TenantConfigurationLoader _configLoader;

        public string Name => "HeaderStrategy";
        public int Priority { get; }
        public bool IsEnabled { get; }
        public string HeaderName { get; }

        public HeaderTenantStrategy(TenantConfigurationLoader configLoader)
        {
            _configLoader = configLoader;

            var strategies = _configLoader.Strategies;
            IsEnabled = strategies.Header.Enabled;
            Priority = strategies.Header.Priority;
            HeaderName = strategies.Header.HeaderName ?? "X-Tenant-Id";
        }

        public Task<TenantStrategyResult> ResolveAsync(HttpListenerContext context)
        {
            if (!IsEnabled)
                return Task.FromResult(TenantStrategyResult.NotApplicable());

            try
            {
                var tenantId = context.Request.Headers[HeaderName];

                if (string.IsNullOrEmpty(tenantId))
                    return Task.FromResult(TenantStrategyResult.NotApplicable());

                return Task.FromResult(TenantStrategyResult.Found(tenantId));
            }
            catch (Exception)
            {
                return Task.FromResult(TenantStrategyResult.Failed("Error reading tenant header"));
            }
        }
    }
}