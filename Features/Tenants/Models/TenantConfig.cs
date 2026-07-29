namespace FastApi_NetCore.Features.Tenants.Models
{
    public class TenantConfigSection
    {
        public bool Enabled { get; set; } = false;
        public string Mode { get; set; } = "UserGlobalWithTenantId";
        public string DefaultTenantId { get; set; } = "default";
        public bool AllowFallback { get; set; } = true;
        public TenantStrategiesConfig Strategies { get; set; } = new();
        public Dictionary<string, Tenant> Tenants { get; set; } = new();
    }

    public class TenantStrategiesConfig
    {
        public StrategyConfig ApiKey { get; set; } = new() { Enabled = true, Priority = 1 };
        public StrategyConfig Header { get; set; } = new() { Enabled = false, HeaderName = "X-Tenant-Id", Priority = 2 };
        public StrategyConfig Subdomain { get; set; } = new() { Enabled = false, Priority = 3 };
    }

    public class StrategyConfig
    {
        public bool Enabled { get; set; }
        public int Priority { get; set; }
        public string? HeaderName { get; set; }
    }

    public class Tenant
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ConnectionString { get; set; } = string.Empty;
        public TenantConfig? Config { get; set; }
        public bool Enabled { get; set; } = true;
    }

    public class TenantConfig
    {
        public int RateLimit { get; set; } = 1000;
        public int MaxConnections { get; set; } = 1000;
        public Dictionary<string, object> CustomSettings { get; set; } = new();
    }
}