namespace FastApi_NetCore.Core.Configuration
{
    public sealed class DatabaseConfig
    {
        public string Provider { get; set; } = "SqlServer";
        public int PoolSize { get; set; } = 100;
        public int ConnectionTimeoutSeconds { get; set; } = 30;
        public int CommandTimeoutSeconds { get; set; } = 60;
        public int MaxRetries { get; set; } = 3;
        public bool EnableMetrics { get; set; } = true;
        public bool EnableHealthCheck { get; set; } = true;
        public int HealthCheckIntervalSeconds { get; set; } = 30;
        public string CircuitBreakerName { get; set; } = "Database";
        public int CircuitBreakerFailureThreshold { get; set; } = 5;
        public int CircuitBreakerOpenTimeoutSeconds { get; set; } = 30;
    }
}
