using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Contracts.Data;
using FastApi_NetCore.Core.Contracts.Pooling;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Resilience;
using FastApi_NetCore.Features.Logging;
using System;
using System.Diagnostics;

namespace FastApi_NetCore.Core.Data
{
    public sealed class DbConnectionPool : IDbConnectionPool, IDisposable
    {
        private readonly IDbConnectionFactory _factory;
        private readonly ObjectPool<PooledDbConnection> _innerPool;
        private readonly CircuitBreakerManager _circuitBreakerManager;
        private readonly ILoggerService _logger;
        private readonly PerformanceLogAggregator? _metrics;
        private readonly DatabaseConfig _config;

        private long _totalAcquisitions;
        private long _totalReleases;
        private long _totalConnectionErrors;
        private long _totalCommandExecutions;
        private long _totalConnectionWaitTimeMs;
        private DateTime _lastAcquisitionTime;
        private DateTime _lastReleaseTime;

        public DbConnectionPool(
            IDbConnectionFactory factory,
            ILoggerService logger,
            PerformanceLogAggregator? metrics,
            CircuitBreakerManager circuitBreakerManager,
            DatabaseConfig config)
        {
            _factory = factory;
            _logger = logger;
            _metrics = metrics;
            _circuitBreakerManager = circuitBreakerManager;
            _config = config;

            _innerPool = new ObjectPool<PooledDbConnection>(
                CreatePooledConnection,
                null,
                config.PoolSize);
        }

        public async Task<PooledDbConnection> AcquireAsync(CancellationToken cancellationToken = default)
        {
            var startTime = DateTime.UtcNow;

            try
            {
                var pooled = _innerPool.Get().Object;
                var connection = pooled.Connection;

                if (!connection.IsOpen)
                {
                    await connection.OpenAsync(cancellationToken);
                }

                Interlocked.Increment(ref _totalAcquisitions);
                _lastAcquisitionTime = DateTime.UtcNow;

                long waitTimeMs = (long)(DateTime.UtcNow - startTime).TotalMilliseconds;
                Interlocked.Add(ref _totalConnectionWaitTimeMs, waitTimeMs);

                RecordMetrics("Acquire", waitTimeMs, true);

                if (_config.EnableMetrics)
                {
                    _logger.LogInformation($"[DB-POOL] Acquired connection in {waitTimeMs}ms");
                }

                return pooled;
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _totalConnectionErrors);
                RecordMetrics("Acquire", 0, false);
                _logger.LogError($"[DB-POOL] Failed to acquire connection: {ex.Message}");
                throw;
            }
        }

        public async Task<T> ExecuteAsync<T>(
            Func<PooledDbConnection, Task<T>> operation,
            CancellationToken cancellationToken = default)
        {
            async Task<T> ExecuteWithPoolAsync()
            {
                var pooled = await AcquireAsync(cancellationToken).ConfigureAwait(false);
                var startTime = Stopwatch.StartNew();

                try
                {
                    var result = await operation(pooled).ConfigureAwait(false);
                    Interlocked.Increment(ref _totalCommandExecutions);
                    RecordCommandMetrics(startTime.Elapsed, true);
                    return result;
                }
                catch (Exception ex)
                {
                    RecordCommandMetrics(startTime.Elapsed, false);
                    throw;
                }
                finally
                {
                    Return(pooled);
                }
            }

            return await _circuitBreakerManager.ExecuteAsync(_config.CircuitBreakerName, ExecuteWithPoolAsync);
        }

        public void Return(PooledDbConnection pooled)
        {
            try
            {
                if (pooled.Connection.IsOpen)
                {
                    pooled.Connection.Close();
                }

                Interlocked.Increment(ref _totalReleases);
                _lastReleaseTime = DateTime.UtcNow;

                if (_config.EnableMetrics)
                {
                    _logger.LogInformation("[DB-POOL] Connection returned to pool");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[DB-POOL] Error closing connection: {ex.Message}");
            }
            finally
            {
                _innerPool.Return(pooled);
            }
        }

        private PooledDbConnection CreatePooledConnection()
        {
            var connection = _factory.CreateConnection();
            var pooled = new PooledDbConnection(
                connection,
                Return);

            if (_config.EnableMetrics)
            {
                _logger.LogInformation("[DB-POOL] New connection created");
            }

            return pooled;
        }

        private void RecordMetrics(string operation, long durationMs, bool success)
        {
            _metrics?.RecordDatabaseOperation(operation, durationMs, success);
        }

        private void RecordCommandMetrics(TimeSpan duration, bool success)
        {
            _metrics?.RecordDatabaseOperation("Execute", (long)duration.TotalMilliseconds, success);
        }

        public DbConnectionStatistics GetStatistics()
        {
            var innerStats = _innerPool.GetStatistics();

            var totalAcq = Interlocked.Read(ref _totalAcquisitions);
            var avgWait = totalAcq > 0
                ? (double)Interlocked.Read(ref _totalConnectionWaitTimeMs) / totalAcq
                : 0;

            return new DbConnectionStatistics
            {
                TotalAcquisitions = totalAcq,
                TotalReleases = Interlocked.Read(ref _totalReleases),
                CurrentPooledConnections = innerStats.AvailableObjects,
                TotalConnectionErrors = Interlocked.Read(ref _totalConnectionErrors),
                TotalCommandExecutions = Interlocked.Read(ref _totalCommandExecutions),
                AverageConnectionWaitTimeMs = avgWait,
                LastAcquisitionTime = _lastAcquisitionTime,
                LastReleaseTime = _lastReleaseTime
            };
        }

        public void Dispose()
        {
            _innerPool.Dispose();
        }
    }
}
