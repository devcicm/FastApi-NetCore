namespace FastApi_NetCore.Core.Interfaces.Observability
{
    public interface IHealthCheck
    {
        string Name { get; }
        Task<HealthCheckResult> CheckAsync(CancellationToken cancellationToken = default);
    }

    public readonly struct HealthCheckResult
    {
        public HealthStatus Status { get; init; }
        public string? Message { get; init; }
        public TimeSpan Duration { get; init; }
        public IReadOnlyDictionary<string, object> Data { get; init; }

        public static HealthCheckResult Healthy(string? message = null, IReadOnlyDictionary<string, object>? data = null)
            => new() { Status = HealthStatus.Healthy, Message = message, Data = data ?? EmptyData };

        public static HealthCheckResult Unhealthy(string message, IReadOnlyDictionary<string, object>? data = null)
            => new() { Status = HealthStatus.Unhealthy, Message = message, Data = data ?? EmptyData };

        public static HealthCheckResult Degraded(string message, IReadOnlyDictionary<string, object>? data = null)
            => new() { Status = HealthStatus.Degraded, Message = message, Data = data ?? EmptyData };

        private static readonly Dictionary<string, object> EmptyData = new();
    }

    public enum HealthStatus
    {
        Healthy,
        Unhealthy,
        Degraded
    }
}
