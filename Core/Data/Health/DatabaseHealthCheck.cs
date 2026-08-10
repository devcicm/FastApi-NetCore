using FastApi_NetCore.Core.Contracts.Data;
using FastApi_NetCore.Core.Interfaces.Observability;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Data.Health
{
    public sealed class DatabaseHealthCheck : IHealthCheck
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly string _connectionString;
        private readonly int _timeoutSeconds;

        public string Name => "Database";

        public DatabaseHealthCheck(IDbConnectionFactory connectionFactory, string connectionString, int timeoutSeconds = 5)
        {
            _connectionFactory = connectionFactory;
            _connectionString = connectionString;
            _timeoutSeconds = timeoutSeconds;
        }

        public async Task<HealthCheckResult> CheckAsync(CancellationToken cancellationToken = default)
        {
            var startTime = DateTime.UtcNow;
            var duration = TimeSpan.Zero;

            try
            {
                await using var connection = _connectionFactory.CreateConnection(_connectionString);
                await connection.OpenAsync(cancellationToken);

                duration = DateTime.UtcNow - startTime;

                var result = HealthCheckResult.Healthy(
                    $"Database connection successful ({duration.TotalMilliseconds:F1}ms)",
                    new Dictionary<string, object>
                    {
                        ["Provider"] = connection.GetType().Name,
                        ["DurationMs"] = duration.TotalMilliseconds
                    });

                connection.Close();
                return result;
            }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
            {
                duration = DateTime.UtcNow - startTime;
                return HealthCheckResult.Unhealthy(
                    $"Database connection timeout after {_timeoutSeconds}s",
                    new Dictionary<string, object>
                    {
                        ["Error"] = ex.Message,
                        ["DurationMs"] = duration.TotalMilliseconds
                    });
            }
            catch (Exception ex)
            {
                duration = DateTime.UtcNow - startTime;
                return HealthCheckResult.Unhealthy(
                    $"Database connection failed: {ex.Message}",
                    new Dictionary<string, object>
                    {
                        ["Error"] = ex.GetType().Name,
                        ["DurationMs"] = duration.TotalMilliseconds
                    });
            }
        }
    }
}
