using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Contracts.Data;
using FastApi_NetCore.Core.Data;
using FastApi_NetCore.Core.Resilience;
using FastApi_NetCore.Core.Data.Sql;
using FastApi_NetCore.Tests.DbLoad.Models;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Tests.DbLoad
{
    public sealed class DbLoadTestRunner
    {
        private readonly DbLoadConfig _config;
        private readonly IDbConnectionPool _pool;
        private readonly ConcurrentBag<long> _latencies;
        private long _successCount;
        private long _failureCount;

        public DbLoadTestRunner(DbLoadConfig config)
        {
            _config = config;

            var factory = new SqlServerConnectionFactory(config.ConnectionString);
            var logger = new ConsoleLogger();

            var dbConfig = new DatabaseConfig
            {
                PoolSize = config.PoolSize,
                EnableMetrics = false
            };

            _pool = new DbConnectionPool(factory, logger, null, new CircuitBreakerManager(), dbConfig);
            _latencies = new ConcurrentBag<long>();
        }

        public async Task<DbLoadResult> RunAsync(CancellationToken ct = default)
        {
            Console.WriteLine($"Starting DB load test:");
            Console.WriteLine($"  Pool Size: {_config.PoolSize}");
            Console.WriteLine($"  Concurrent Clients: {_config.ConcurrentClients}");
            Console.WriteLine($"  Iterations per Client: {_config.Iterations}");
            Console.WriteLine($"  Total Operations: {_config.ConcurrentClients * _config.Iterations}");
            Console.WriteLine();

            var sw = Stopwatch.StartNew();
            var tasks = new Task[_config.ConcurrentClients];

            for (int i = 0; i < _config.ConcurrentClients; i++)
            {
                tasks[i] = Task.Run(async () => await RunClientAsync(i, ct), ct);
            }

            await Task.WhenAll(tasks);
            sw.Stop();

            var poolStats = _pool.GetStatistics();
            var sortedLatencies = _latencies.OrderBy(x => x).ToList();

            return new DbLoadResult
            {
                TotalOperations = _config.ConcurrentClients * _config.Iterations,
                SuccessfulOperations = _successCount,
                FailedOperations = _failureCount,
                MeanLatencyMs = sortedLatencies.Count > 0 ? sortedLatencies.Average() : 0,
                P50LatencyMs = GetPercentile(sortedLatencies, 0.50),
                P95LatencyMs = GetPercentile(sortedLatencies, 0.95),
                P99LatencyMs = GetPercentile(sortedLatencies, 0.99),
                PoolStats = poolStats,
                DurationMs = sw.ElapsedMilliseconds
            };
        }

        private async Task RunClientAsync(int clientId, CancellationToken ct)
        {
            for (int i = 0; i < _config.Iterations; i++)
            {
                if (ct.IsCancellationRequested) break;

                var sw = Stopwatch.StartNew();
                try
                {
                    await _pool.ExecuteAsync<int>(async conn =>
                    {
                        var cmd = conn.Connection.CreateCommand("SELECT COUNT(*) FROM Products");
                        var count = await cmd.ExecuteScalarAsync(ct);
                        return (int)(count ?? 0);
                    }, ct);

                    Interlocked.Increment(ref _successCount);
                    _latencies.Add(sw.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _failureCount);
                    _latencies.Add(sw.ElapsedMilliseconds);
                    if (_failureCount < 10)
                    {
                        Console.WriteLine($"  [ERROR] Client {clientId}, Iteration {i}: {ex.Message}");
                    }
                }
            }
        }

        private static double GetPercentile(System.Collections.Generic.List<long> sortedValues, double percentile)
        {
            if (sortedValues.Count == 0) return 0;
            var index = (int)Math.Ceiling(percentile * sortedValues.Count) - 1;
            var actualIndex = Math.Max(0, Math.Min(index, sortedValues.Count - 1));
            return sortedValues[actualIndex];
        }

        public void Dispose()
        {
            _pool.Dispose();
        }

        private class ConsoleLogger : Core.Interfaces.ILoggerService
        {
            public void LogDebug(string message) { }
            public void LogInformation(string message) { Console.WriteLine($"  [INFO] {message}"); }
            public void LogWarning(string message) { Console.WriteLine($"  [WARN] {message}"); }
            public void LogError(string message) { Console.WriteLine($"  [ERROR] {message}"); }
            public void LogCritical(string message) { Console.WriteLine($"  [CRIT] {message}"); }
            public void LogTrace(string message) { }
            public void Dispose() { }
        }
    }
}
