namespace FastApi_NetCore.Core.Cpanel.Configuration
{
    public class CpanelConfig
    {
        public bool Enabled { get; set; } = false;
        public int Port { get; set; } = 15100;
        public bool RequireAuthentication { get; set; } = true;
        public string[] AllowedRoles { get; set; } = { "Admin", "CpanelAdmin" };
        public string[] AllowedOrigins { get; set; } = { "http://localhost:*" };

        public bool EnableRealTimeEvents { get; set; } = true;
        public int EventBufferSize { get; set; } = 1000;
        public int MaxEventsPerSecond { get; set; } = 100;

        public int MetricsRefreshIntervalSeconds { get; set; } = 5;
        public int TenantRefreshIntervalSeconds { get; set; } = 30;
        public int ContractCheckIntervalMinutes { get; set; } = 15;

        public string DataStorePath { get; set; } = "Core/Cpanel/Data/";
        public bool EnableFileWatcher { get; set; } = true;

        public JwtConfig Jwt { get; set; } = new();
        public SecurityConfig Security { get; set; } = new();
        public NotificationChannelsConfig? NotificationChannels { get; set; }
    }

    public class NotificationChannelsConfig
    {
        public ChannelConfigEntry Console { get; set; } = new();
        public ChannelConfigEntry SSE { get; set; } = new();
        public ChannelConfigEntry Webhook { get; set; } = new();
        public ChannelConfigEntry Email { get; set; } = new();
        public ChannelConfigEntry InMemory { get; set; } = new();
    }

    public class ChannelConfigEntry
    {
        public bool Enabled { get; set; } = true;
        public string MinSeverity { get; set; } = "Info";
        public List<string> EventTypes { get; set; } = new();
        public Dictionary<string, string> ExtraSettings { get; set; } = new();
    }

    public class JwtConfig
    {
        public string SecretKey { get; set; } = "cpanel_secret_key_for_jwt_signing_minimum_32_chars";
        public string Issuer { get; set; } = "FastApi_Cpanel";
        public string Audience { get; set; } = "FastApi_Cpanel";
        public int ExpirationMinutes { get; set; } = 480;
        public int RefreshExpirationMinutes { get; set; } = 1440;
    }

    public class SecurityConfig
    {
        public bool RequireStrongPasswords { get; set; } = true;
        public int MinPasswordLength { get; set; } = 8;
        public int MaxLoginAttempts { get; set; } = 5;
        public int LockoutDurationMinutes { get; set; } = 15;
        public bool EnableAuditLog { get; set; } = true;
    }
}
