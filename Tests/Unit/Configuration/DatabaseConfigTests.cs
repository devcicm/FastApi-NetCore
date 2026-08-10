using FastApi_NetCore.Core.Configuration;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using System.Text;
using Xunit;

namespace FastApi_NetCore.Tests.Unit.Configuration
{
    public class DatabaseConfigTests
    {
        [Fact]
        public void Defaults_AreSafeValues()
        {
            var config = new DatabaseConfig();

            Assert.Equal(100, config.PoolSize);
            Assert.Equal(30, config.ConnectionTimeoutSeconds);
            Assert.Equal(60, config.CommandTimeoutSeconds);
            Assert.Equal(3, config.MaxRetries);
            Assert.True(config.EnableMetrics);
            Assert.True(config.EnableHealthCheck);
            Assert.Equal(30, config.HealthCheckIntervalSeconds);
            Assert.Equal("Database", config.CircuitBreakerName);
            Assert.Equal(5, config.CircuitBreakerFailureThreshold);
            Assert.Equal(30, config.CircuitBreakerOpenTimeoutSeconds);
        }

        [Fact]
        public void PoolSize_CanBeModified()
        {
            var config = new DatabaseConfig { PoolSize = 50 };
            Assert.Equal(50, config.PoolSize);
        }

        [Fact]
        public void Bind_FromJsonConfiguration()
        {
            var json = @"{
                ""DatabaseConfig"": {
                    ""PoolSize"": 200,
                    ""ConnectionTimeoutSeconds"": 60,
                    ""CommandTimeoutSeconds"": 120,
                    ""MaxRetries"": 5,
                    ""EnableMetrics"": false,
                    ""EnableHealthCheck"": false,
                    ""HealthCheckIntervalSeconds"": 60,
                    ""CircuitBreakerName"": ""TestDb"",
                    ""CircuitBreakerFailureThreshold"": 10,
                    ""CircuitBreakerOpenTimeoutSeconds"": 60
                }
            }";

            var config = new ConfigurationBuilder()
                .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json)))
                .Build()
                .GetSection("DatabaseConfig")
                .Get<DatabaseConfig>();

            Assert.NotNull(config);
            Assert.Equal(200, config.PoolSize);
            Assert.Equal(60, config.ConnectionTimeoutSeconds);
            Assert.Equal(120, config.CommandTimeoutSeconds);
            Assert.Equal(5, config.MaxRetries);
            Assert.False(config.EnableMetrics);
            Assert.False(config.EnableHealthCheck);
            Assert.Equal(60, config.HealthCheckIntervalSeconds);
            Assert.Equal("TestDb", config.CircuitBreakerName);
            Assert.Equal(10, config.CircuitBreakerFailureThreshold);
            Assert.Equal(60, config.CircuitBreakerOpenTimeoutSeconds);
        }

        [Fact]
        public void PartialJson_BindsOnlySpecifiedValues()
        {
            var json = @"{
                ""DatabaseConfig"": {
                    ""PoolSize"": 150
                }
            }";

            var config = new ConfigurationBuilder()
                .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json)))
                .Build()
                .GetSection("DatabaseConfig")
                .Get<DatabaseConfig>();

            Assert.NotNull(config);
            Assert.Equal(150, config.PoolSize);
            Assert.Equal(30, config.ConnectionTimeoutSeconds);
            Assert.Equal(5, config.CircuitBreakerFailureThreshold);
        }

    }
}
