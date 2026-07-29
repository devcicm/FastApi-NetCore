using System.Net;
using FastApi_NetCore.Features.Tenants.Contracts;
using FastApi_NetCore.Features.Tenants.Configuration;

namespace FastApi_NetCore.Features.Tenants.Services.Strategies
{
    public class SubdomainTenantStrategy : ITenantStrategy
    {
        private readonly TenantConfigurationLoader _configLoader;

        public string Name => "SubdomainStrategy";
        public int Priority { get; }
        public bool IsEnabled { get; }

        public SubdomainTenantStrategy(TenantConfigurationLoader configLoader)
        {
            _configLoader = configLoader;

            var strategies = _configLoader.Strategies;
            IsEnabled = strategies.Subdomain.Enabled;
            Priority = strategies.Subdomain.Priority;
        }

        public Task<TenantStrategyResult> ResolveAsync(HttpListenerContext context)
        {
            if (!IsEnabled)
                return Task.FromResult(TenantStrategyResult.NotApplicable());

            try
            {
                var host = context.Request.UserHostName;
                if (string.IsNullOrEmpty(host))
                    return Task.FromResult(TenantStrategyResult.NotApplicable());

                var parts = host.Split('.');
                if (parts.Length < 2)
                    return Task.FromResult(TenantStrategyResult.NotApplicable());

                var subdomain = parts[0];
                if (subdomain.Equals("www", StringComparison.OrdinalIgnoreCase))
                    return Task.FromResult(TenantStrategyResult.NotApplicable());

                return Task.FromResult(TenantStrategyResult.Found(subdomain));
            }
            catch (Exception)
            {
                return Task.FromResult(TenantStrategyResult.Failed("Error extracting subdomain"));
            }
        }
    }
}