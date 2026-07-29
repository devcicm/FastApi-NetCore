using System.Net;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Features.Tenants.Contracts;
using FastApi_NetCore.Features.Tenants.Configuration;
using FastApi_NetCore.Features.Tenants.Models;

namespace FastApi_NetCore.Features.Tenants.Services.Strategies
{
    public class ApiKeyTenantStrategy : ITenantStrategy
    {
        private readonly IApiKeyService _apiKeyService;
        private readonly TenantConfigurationLoader _configLoader;
        private readonly ILoggerService _logger;

        public string Name => "ApiKeyStrategy";
        public int Priority { get; }
        public bool IsEnabled { get; }

        public ApiKeyTenantStrategy(
            IApiKeyService apiKeyService,
            TenantConfigurationLoader configLoader,
            ILoggerService logger)
        {
            _apiKeyService = apiKeyService;
            _configLoader = configLoader;
            _logger = logger;

            var strategies = _configLoader.Strategies;
            IsEnabled = strategies.ApiKey.Enabled;
            Priority = strategies.ApiKey.Priority;
        }

        public Task<TenantStrategyResult> ResolveAsync(HttpListenerContext context)
        {
            if (!IsEnabled)
                return Task.FromResult(TenantStrategyResult.NotApplicable());

            try
            {
                var apiKeyHeader = _configLoader.Load().Strategies.ApiKey.HeaderName ?? "X-API-Key";
                var apiKey = context.Request.Headers[apiKeyHeader];

                if (string.IsNullOrEmpty(apiKey))
                    return Task.FromResult(TenantStrategyResult.NotApplicable());

                var tenantId = _apiKeyService.GetTenantId(apiKey);
                if (string.IsNullOrEmpty(tenantId))
                {
                    _logger.LogWarning($"[TENANT] API Key found but no tenantId associated: {apiKey[..Math.Min(8, apiKey.Length)]}...");
                    return Task.FromResult(TenantStrategyResult.Failed("API Key has no tenant associated"));
                }

                return Task.FromResult(TenantStrategyResult.Found(tenantId));
            }
            catch (Exception ex)
            {
                _logger.LogError($"[TENANT] Error resolving tenant via API Key: {ex.Message}");
                return Task.FromResult(TenantStrategyResult.Failed(ex.Message));
            }
        }
    }
}