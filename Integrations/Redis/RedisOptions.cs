using System;

namespace FastApi_NetCore.Integrations.Redis
{
    public class RedisOptions
    {
        public bool Enabled { get; set; } = false;
        public string ConnectionString { get; set; } = "localhost:6379";
        public string? Password { get; set; }
        public int DefaultDatabase { get; set; } = 0;
        public int ConnectTimeoutMs { get; set; } = 5000;
        public int SyncTimeoutMs { get; set; } = 5000;
        public int ReconnectRetryDelayMs { get; set; } = 1000;
        public int MaxReconnectAttempts { get; set; } = 3;
        public bool AbortOnConnectFail { get; set; } = false;
        public bool AllowAdmin { get; set; } = false;
        
        public string ConnectionStringWithPassword => 
            !string.IsNullOrEmpty(Password) 
                ? $"{ConnectionString},password={Password}" 
                : ConnectionString;
    }
}
