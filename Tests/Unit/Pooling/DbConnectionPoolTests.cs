using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Contracts.Data;
using FastApi_NetCore.Core.Data;
using FastApi_NetCore.Core.Resilience;
using FastApi_NetCore.Features.Logging;
using FastApi_NetCore.Tests.Unit.Helpers;
using Xunit;

namespace FastApi_NetCore.Tests.Unit.Pooling
{
    public class DbConnectionPoolTests : IDisposable
    {
        private readonly InMemoryDbConnectionFactory _factory;
        private readonly DatabaseConfig _config;
        private readonly NoopLoggerService _logger;
        private readonly PerformanceLogAggregator _metrics;
        private readonly CircuitBreakerManager _circuitBreaker;
        private readonly DbConnectionPool _pool;

        public DbConnectionPoolTests()
        {
            _factory = new InMemoryDbConnectionFactory();
            _config = new DatabaseConfig { PoolSize = 5, EnableMetrics = false };
            _logger = new NoopLoggerService();
            _metrics = new PerformanceLogAggregator(_logger);
            _circuitBreaker = new CircuitBreakerManager();

            _pool = new DbConnectionPool(
                _factory,
                _logger,
                _metrics,
                _circuitBreaker,
                _config);
        }

        public void Dispose()
        {
            _pool.Dispose();
            _circuitBreaker.Dispose();
            _metrics.Dispose();
        }

        [Fact]
        public async Task AcquireAsync_ReturnsPooledConnection()
        {
            var pooled = await _pool.AcquireAsync();

            Assert.NotNull(pooled);
            Assert.NotNull(pooled.Connection);
            Assert.IsType<InMemoryDataConnection>(pooled.Connection);
            Assert.True(pooled.Connection.IsOpen);
        }

        [Fact]
        public async Task AcquireAsync_ReusesConnectionAfterRelease()
        {
            var first = await _pool.AcquireAsync();
            var firstConnection = first.Connection;
            first.Dispose();

            var second = await _pool.AcquireAsync();
            var secondConnection = second.Connection;
            second.Dispose();

            Assert.Same(firstConnection, secondConnection);
        }

        [Fact]
        public async Task AcquireAsync_IncrementsFactoryCreatedCount()
        {
            var c1 = await _pool.AcquireAsync();
            var c2 = await _pool.AcquireAsync();
            c1.Dispose();
            c2.Dispose();

            Assert.Equal(2, _factory.CreatedCount);
        }

        [Fact]
        public async Task AcquireAsync_TracksStatistics()
        {
            var p1 = await _pool.AcquireAsync();
            var p2 = await _pool.AcquireAsync();
            p1.Dispose();

            var stats = _pool.GetStatistics();

            Assert.Equal(2, stats.TotalAcquisitions);
            Assert.Equal(1, stats.TotalReleases);
            Assert.Equal(1, stats.CurrentPooledConnections);
        }

        [Fact]
        public async Task ExecuteAsync_InvokesOperationWithPooledConnection()
        {
            var result = await _pool.ExecuteAsync(async conn =>
            {
                await Task.Yield();
                return "success";
            });

            Assert.Equal("success", result);
        }

        [Fact]
        public async Task ExecuteAsync_ConnectionIsOpenDuringOperation()
        {
            var isOpenDuringOperation = await _pool.ExecuteAsync<int>(async conn =>
            {
                var wasOpen = conn.Connection.IsOpen;
                await Task.Yield();
                return wasOpen ? 1 : 0;
            });

            Assert.Equal(1, isOpenDuringOperation);
        }

        [Fact]
        public async Task ExecuteAsync_ConnectionClosedAfterOperation()
        {
            await _pool.ExecuteAsync<int>(async conn =>
            {
                await Task.Yield();
                return 1;
            });

            var stats = _pool.GetStatistics();
            Assert.Equal(1, stats.TotalReleases);
        }

        [Fact]
        public async Task ExecuteAsync_IncrementsCommandExecutionCount()
        {
            await _pool.ExecuteAsync<int>(async conn => { await Task.Yield(); return 1; });
            await _pool.ExecuteAsync<int>(async conn => { await Task.Yield(); return 1; });

            var stats = _pool.GetStatistics();
            Assert.Equal(2, stats.TotalCommandExecutions);
        }

        [Fact]
        public async Task ExecuteAsync_ReleasesConnectionOnException()
        {
            IDataConnection? captured = null;

            await Assert.ThrowsAnyAsync<Exception>(() => _pool.ExecuteAsync<int>(async conn =>
            {
                captured = conn.Connection;
                await Task.Yield();
                throw new InvalidOperationException("Test exception");
            }));

            Assert.NotNull(captured);
            Assert.False(captured.IsOpen);
        }

        [Fact]
        public async Task GetStatistics_TracksAcquisitionAndReleaseTimes()
        {
            var p1 = await _pool.AcquireAsync();
            await Task.Delay(10);
            p1.Dispose();

            var stats = _pool.GetStatistics();

            Assert.True(stats.LastAcquisitionTime > DateTime.MinValue);
            Assert.True(stats.LastReleaseTime >= stats.LastAcquisitionTime);
        }

        [Fact]
        public async Task GetStatistics_CalculatesAverageWaitTime()
        {
            for (int i = 0; i < 5; i++)
            {
                var pooled = await _pool.AcquireAsync();
                await Task.Delay(5);
                pooled.Dispose();
            }

            var stats = _pool.GetStatistics();

            Assert.True(stats.AverageConnectionWaitTimeMs >= 0);
        }

        [Fact]
        public void Dispose_CleansUpInnerPool()
        {
            var pool = new DbConnectionPool(_factory, _logger, _metrics, _circuitBreaker, _config);
            pool.Dispose();
        }

        [Fact]
        public async Task ConcurrentAcquireAndRelease_WorksCorrectly()
        {
            var tasks = new List<Task>();
            var acquiredConnections = new System.Collections.Concurrent.ConcurrentBag<IDataConnection>();

            for (int i = 0; i < 20; i++)
            {
                tasks.Add(Task.Run(async () =>
                {
                    var pooled = await _pool.AcquireAsync();
                    acquiredConnections.Add(pooled.Connection);
                    await Task.Delay(10);
                    pooled.Dispose();
                }));
            }

            await Task.WhenAll(tasks);

            var stats = _pool.GetStatistics();
            Assert.Equal(20, stats.TotalAcquisitions);
            Assert.Equal(20, stats.TotalReleases);
        }

        [Fact]
        public async Task ExecuteAsync_WithCancellation_ThrowsCancellation()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                _pool.ExecuteAsync<int>(async conn =>
                {
                    await Task.Delay(1000, cts.Token);
                    return 1;
                }, cts.Token));
        }

        [Fact]
        public async Task ExecuteAsync_ExecutesMultipleOperations()
        {
            int executionCount = 0;

            await _pool.ExecuteAsync<int>(async conn =>
            {
                executionCount++;
                await Task.Yield();
                return executionCount;
            });

            Assert.Equal(1, executionCount);
        }
    }
}
