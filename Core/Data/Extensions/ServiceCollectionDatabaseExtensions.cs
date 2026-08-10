using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Contracts.Data;
using FastApi_NetCore.Core.Data;
using FastApi_NetCore.Core.Data.Health;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Observability;
using FastApi_NetCore.Core.Resilience;
using FastApi_NetCore.Features.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace FastApi_NetCore.Core.Data.Extensions
{
    public static class ServiceCollectionDatabaseExtensions
    {
        public static IServiceCollection AddDatabase(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var databaseConfig = configuration.GetSection("DatabaseConfig").Get<DatabaseConfig>()
                ?? new DatabaseConfig();

            services.AddSingleton(databaseConfig);

            return services;
        }

        public static IServiceCollection AddDatabasePool(
            this IServiceCollection services,
            IConfiguration configuration,
            IDbConnectionFactory connectionFactory)
        {
            var databaseConfig = configuration.GetSection("DatabaseConfig").Get<DatabaseConfig>()
                ?? new DatabaseConfig();

            services.AddSingleton(databaseConfig);
            services.AddSingleton<IDbConnectionFactory>(connectionFactory);

            services.AddSingleton<CircuitBreakerManager>(sp => new CircuitBreakerManager(
                new CircuitBreakerConfiguration
                {
                    DefaultPolicy = new CircuitBreakerPolicy
                    {
                        FailureThreshold = databaseConfig.CircuitBreakerFailureThreshold,
                        OpenTimeout = TimeSpan.FromSeconds(databaseConfig.CircuitBreakerOpenTimeoutSeconds)
                    }
                }));

            services.AddSingleton<IDbConnectionPool>(sp => new DbConnectionPool(
                sp.GetRequiredService<IDbConnectionFactory>(),
                sp.GetRequiredService<ILoggerService>(),
                sp.GetService<PerformanceLogAggregator>(),
                sp.GetRequiredService<CircuitBreakerManager>(),
                sp.GetRequiredService<DatabaseConfig>()));

            return services;
        }

        public static IServiceCollection AddDatabaseHealthCheck(
            this IServiceCollection services,
            string connectionString,
            int timeoutSeconds = 5)
        {
            services.AddSingleton<IHealthCheck>(sp => new DatabaseHealthCheck(
                sp.GetRequiredService<IDbConnectionFactory>(),
                connectionString,
                timeoutSeconds));

            return services;
        }
    }
}
