using FastApi_NetCore.Features.Tenants.Models;
using Microsoft.Extensions.Configuration;

namespace FastApi_NetCore.Features.Tenants.Configuration
{
    public class TenantConfigurationLoader
    {
        private readonly IConfiguration _configuration;
        private TenantConfigSection? _config;

        public TenantConfigurationLoader(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public TenantConfigSection Load()
        {
            if (_config != null)
                return _config;

            var section = _configuration.GetSection("TenantConfig");
            if (!section.Exists())
            {
                _config = new TenantConfigSection { Enabled = false };
                return _config;
            }

            _config = new TenantConfigSection();
            section.Bind(_config);

            return _config;
        }

        public bool IsEnabled => Load().Enabled;
        public string DefaultTenantId => Load().DefaultTenantId;
        public TenantStrategiesConfig Strategies => Load().Strategies;
        public Dictionary<string, Tenant> Tenants => Load().Tenants;
    }
}