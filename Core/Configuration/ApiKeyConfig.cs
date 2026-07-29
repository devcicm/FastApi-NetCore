using System;

namespace FastApi_NetCore.Core.Configuration
{
    public class ApiKeyConfig
    {
        public string HeaderName { get; set; } = "X-API-Key";
        public bool RequireApiKey { get; set; } = false;
        public bool EnableDynamicGeneration { get; set; } = true;
        public string[] DefaultRoles { get; set; } = new[] { "User" };
        public int MaxKeysPerUser { get; set; } = 10;
        public int DefaultExpirationDays { get; set; } = 365;
        public long DefaultTtlSeconds { get; set; } = 31536000;
        public Dictionary<string, StaticApiKeyInfo> StaticKeys { get; set; } = new();
    }

    public class StaticApiKeyInfo
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Owner { get; set; } = string.Empty;
        public string[] Roles { get; set; } = Array.Empty<string>();
        public string[] Permissions { get; set; } = Array.Empty<string>();
        public DateTime? ExpiresAt { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
