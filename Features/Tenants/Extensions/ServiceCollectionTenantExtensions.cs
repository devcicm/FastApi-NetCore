using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Features.Tenants.Configuration;
using FastApi_NetCore.Features.Tenants.Contracts;
using FastApi_NetCore.Features.Tenants.Middleware;
using FastApi_NetCore.Features.Tenants.Models;
using FastApi_NetCore.Features.Tenants.Services;
using FastApi_NetCore.Features.Tenants.Services.Strategies;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FastApi_NetCore.Features.Tenants.Extensions
{
    public static class ServiceCollectionTenantExtensions
    {
        public static IServiceCollection AddMultiTenancy(this IServiceCollection services, IConfiguration configuration)
        {
            var loader = new TenantConfigurationLoader(configuration);
            var config = loader.Load();

            services.AddSingleton(loader);
            services.AddSingleton<ITenantConfigurationProvider>(new TenantConfigurationProvider(loader));

            var isEnabled = config.Enabled;
            services.AddSingleton<ITenantContext>(sp =>
            {
                var logger = sp.GetRequiredService<ILoggerService>();
                if (isEnabled)
                {
                    return new TenantContext(true);
                }
                return new NullTenantContext();
            });

            services.AddSingleton<ITenantResolver>(sp =>
            {
                var configProvider = sp.GetRequiredService<ITenantConfigurationProvider>();
                var resolver = new TenantResolver(configProvider);

                if (config.Strategies.ApiKey.Enabled)
                {
                    var apiKeyService = sp.GetRequiredService<IApiKeyService>();
                    var logger = sp.GetRequiredService<ILoggerService>();
                    resolver.AddStrategy(new ApiKeyTenantStrategy(apiKeyService, loader, logger));
                }

                if (config.Strategies.Header.Enabled)
                {
                    resolver.AddStrategy(new HeaderTenantStrategy(loader));
                }

                if (config.Strategies.Subdomain.Enabled)
                {
                    resolver.AddStrategy(new SubdomainTenantStrategy(loader));
                }

                return resolver;
            });

            services.AddSingleton<ITenantDatabaseProvider, TenantDatabaseProvider>();

            services.AddSingleton<TenantMiddleware>();

            return services;
        }
    }
}