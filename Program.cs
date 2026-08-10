using FastApi_NetCore;
using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Contracts.Events;
using FastApi_NetCore.Core.Contracts.Observability;
using FastApi_NetCore.Core.Contracts.Transport;
using FastApi_NetCore.Core.Data.Extensions;
using FastApi_NetCore.Core.Handlers;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Events;
using FastApi_NetCore.Core.Interfaces.Observability;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Interfaces.Transport;
using FastApi_NetCore.Core.Security;
using FastApi_NetCore.Core.Services.Http;
using FastApi_NetCore.Core.Streaming;
using FastApi_NetCore.Core.Utils;
using FastApi_NetCore.Core.Validation;
using FastApi_NetCore.Features.Authentication;
using FastApi_NetCore.Features.Authentication.CredentialManagement;
using FastApi_NetCore.Features.Authentication.TokenGeneration;
using FastApi_NetCore.Features.Middleware;
using FastApi_NetCore.Features.RateLimit;
using FastApi_NetCore.Features.RequestProcessing;
using FastApi_NetCore.Features.Routing;
using FastApi_NetCore.Features.Tenants.Extensions;
using FastApi_NetCore.Core.Security.WAF;
using FastApi_NetCore.Core.Security.WAF.Contracts;
using FastApi_NetCore.Core.Security.WAF.Models;
using FastApi_NetCore.Core.Security.WAF.Services;
using FastApi_NetCore.Core.Security.WAF.Middleware;
using FastApi_NetCore.Integrations.Redis;
#if ENABLE_CPANEL
using FastApi_NetCore.Core.Cpanel;
using FastApi_NetCore.Core.Cpanel.Configuration;
using FastApi_NetCore.Core.Cpanel.Handlers;
using FastApi_NetCore.Core.Notifications;
using FastApi_NetCore.Core.Services;
#endif
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using static FastApi_NetCore.Core.Services.Http.HttpService;
using ConfigurationManager = FastApi_NetCore.Core.Configuration.ConfigurationManager;

public partial class Program
{
    public static async Task Main(string[] args)
    {
        var contentRoot = AppContext.BaseDirectory;
        Directory.SetCurrentDirectory(contentRoot);

        Console.WriteLine($"Directorio de trabajo: {contentRoot}");
        Console.WriteLine($"Archivos en el directorio: {string.Join(", ", Directory.GetFiles(contentRoot, "*.json"))}");

        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production";

        var host = BuildHost(args);

        var lifecycleManager = host.Services.GetRequiredService<ApplicationLifecycleManager>();
        var logger = host.Services.GetRequiredService<ILoggerService>();

        logger.LogInformation("[MAIN] Iniciando análisis profundo de dependencias con reflexión...");

        var deepAnalyzer = new FastApi_NetCore.Core.Diagnostics.DeepDependencyAnalyzer(host.Services, logger);
        var analysisReport = await deepAnalyzer.AnalyzeAllDependenciesAsync();

        logger.LogInformation($"[MAIN] REPORTE COMPLETO DE DEPENDENCIAS:\n{analysisReport}");

        var httpAnalyzer = new FastApi_NetCore.Core.Diagnostics.HttpConnectionAnalyzer(logger);
        logger.LogInformation("[MAIN] Analizador HTTP creado para diagnóstico de conexiones");

        logger.LogInformation("[MAIN] ===== ANÁLISIS DE DEPENDENCIAS COMPLETADO =====");

        lifecycleManager.RegisterDisposable(host.Services.GetRequiredService<ResourceManager>());
        lifecycleManager.RegisterDisposable(host.Services.GetRequiredService<StringBuilderPool>());
        lifecycleManager.RegisterDisposable(host.Services.GetRequiredService<MemoryStreamPool>());
        lifecycleManager.RegisterDisposable(host.Services.GetRequiredService<LoadBalancedPartitionedRequestProcessor>());
        lifecycleManager.RegisterDisposable(logger);
        lifecycleManager.RegisterDisposable(host);

        logger.LogInformation("[MAIN] Application configured with lifecycle management");

        var apiService = host.Services.GetRequiredService<HttpService.HttpTunnelService>();
#if ENABLE_CPANEL
        var cpanelService = host.Services.GetRequiredService<CpanelService>();
#endif

        try
        {
            if (args.Contains("--headless"))
            {
#if ENABLE_CPANEL
                await StartHeadlessAsync(host, logger, apiService, cpanelService);
#endif
            }
            else
            {
#if ENABLE_CPANEL
                await ShowStartupMenu(host, logger, apiService, cpanelService);
#else
                await StartApiOnlyAsync(host, logger, apiService);
#endif
            }
        }
        finally
        {
            await lifecycleManager.InitiateGracefulShutdownAsync(TimeSpan.FromSeconds(10));
            lifecycleManager.Dispose();
        }
    }

    public static IHost BuildHost(
        string[] args,
        string? httpPrefix = null,
        string? connStr = null,
        Action<IServiceCollection>? configureAdditionalServices = null,
        bool useWindowsService = true)
    {
        var contentRoot = AppContext.BaseDirectory;

        var builder = Host.CreateDefaultBuilder(args)
            .UseContentRoot(contentRoot)
            .ConfigureAppConfiguration((ctx, configBuilder) =>
            {
                configBuilder.SetBasePath(contentRoot);
                configBuilder.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                configBuilder.AddEnvironmentVariables();

                if (httpPrefix != null || connStr != null)
                {
                    var overrides = new Dictionary<string, string?>();
                    if (httpPrefix != null)
                        overrides["ServerConfig:HttpPrefix"] = httpPrefix;
                    if (connStr != null)
                        overrides["ConnectionStrings:DefaultConnection"] = connStr;
                    configBuilder.AddInMemoryCollection(overrides);
                }
            })
            .ConfigureServices((ctx, services) =>
            {
                var configManager = new ConfigurationManager(ctx.Configuration);
                configManager.ConfigureServices(services);

                var serverConfig = configManager.GetServerConfig();

                services.Configure<CredentialConfig>(ctx.Configuration.GetSection("CredentialConfig"));
                services.Configure<ApiKeyConfig>(ctx.Configuration.GetSection("ApiKeyConfig"));
                services.Configure<RateLimitConfig>(ctx.Configuration.GetSection("RateLimitConfig"));

                services.AddSingleton<IHttpResponseHandler, ResponseSerializer>();
                services.AddSingleton<BaseApiHandler>();

                if (serverConfig.EnableApiKeys)
                    services.AddSingleton<IApiKeyService, SecureApiKeyService>();
                else
                    services.AddSingleton<IApiKeyService, SecureApiKeyService>();

                if (serverConfig.EnableRateLimiting)
                    services.AddSingleton<IRateLimitService, RateLimitService>();
                else
                    services.AddSingleton<IRateLimitService, NullRateLimitService>();

                services.AddSingleton<JwtTokenGenerator>();
                services.AddSingleton<ICredentialService, CredentialService>();
                services.AddSingleton<HierarchicalPolicyResolver>();
                services.AddSingleton<PolicyConflictValidator>();
                services.AddSingleton<ApplicationLifecycleManager>();
                services.AddSingleton<ResourceManager>();
                services.AddSingleton<StringBuilderPool>();
                services.AddSingleton<MemoryStreamPool>();

                services.AddSingleton<ICorrelationIdAccessor, CorrelationIdAccessor>();
                services.AddSingleton<ITracer, Tracer>();
                services.AddSingleton<IMetricsCollector, MetricsCollector>();
                services.AddSingleton<IEventPublisher, EventPublisher>();
                services.AddSingleton<IMessageSerializer, JsonMessageSerializer>();

                services.AddScoped<IOperationContext>(provider =>
                {
                    var correlationAccessor = provider.GetRequiredService<ICorrelationIdAccessor>();
                    var tracer = provider.GetRequiredService<ITracer>();
                    return new OperationContext(correlationAccessor, tracer);
                });

                services.AddSingleton<NullCorrelationIdAccessor>();
                services.AddSingleton<NullTracer>();
                services.AddSingleton<NullMetricsCollector>();
                services.AddSingleton<NullOperationContext>();

                services.AddMultiTenancy(ctx.Configuration);

                var wafConfig = ctx.Configuration.GetSection("WafConfig").Get<WafConfig>() ?? new WafConfig();
                services.AddSingleton(wafConfig);
                services.AddSingleton<IWafRuleProvider, WafRuleProvider>();
                services.AddSingleton<IWafManager, WafManager>();
                services.AddSingleton<WafReportingMiddleware>();

                services.Configure<StreamingConfig>(ctx.Configuration.GetSection("StreamingConfig"));
                services.Configure<RedisOptions>(ctx.Configuration.GetSection("RedisConfig"));
                services.AddSingleton<IConnectionRegistry, StreamingConnectionManager>();
                services.AddSingleton<WebSocketHandshake>();
                services.AddSingleton<SseEventFormatter>();
                services.AddSingleton<SseConnectionHandler>();
                services.AddSingleton<WebSocketUpgradeMiddleware>();
                services.AddSingleton<StreamingConnectionMiddleware>();

                services.Configure<PartitioningConfig>(ctx.Configuration.GetSection("PartitioningConfig"));
                services.Configure<LoadBalancingConfig>(ctx.Configuration.GetSection("LoadBalancingConfig"));
                services.Configure<ChannelsConfig>(ctx.Configuration.GetSection("ChannelsConfig"));
                services.Configure<PerformanceProfiles>(ctx.Configuration.GetSection("PerformanceProfiles"));

                services.AddSingleton(provider =>
                {
                    var logger = provider.GetRequiredService<ILoggerService>();
                    var partitioningConfig = ctx.Configuration.GetSection("PartitioningConfig").Get<PartitioningConfig>() ?? new PartitioningConfig();
                    var loadBalancingConfig = ctx.Configuration.GetSection("LoadBalancingConfig").Get<LoadBalancingConfig>() ?? new LoadBalancingConfig();
                    var channelsConfig = ctx.Configuration.GetSection("ChannelsConfig").Get<ChannelsConfig>() ?? new ChannelsConfig();

                    var activeProfileName = ctx.Configuration["ActivePerformanceProfile"] ?? "Development";
                    var performanceProfiles = ctx.Configuration.GetSection("PerformanceProfiles").Get<PerformanceProfiles>() ?? new PerformanceProfiles();

                    PerformanceProfile? activeProfile = activeProfileName switch
                    {
                        "Development" => performanceProfiles.Development,
                        "Testing" => performanceProfiles.Testing,
                        "Production" => performanceProfiles.Production,
                        "HighLoad" => performanceProfiles.HighLoad,
                        "Cloudflare" => performanceProfiles.Cloudflare,
                        _ => null
                    };

                    var effectivePartitioningConfig = partitioningConfig.GetEffectivePartitioningConfig(activeProfile);
                    var effectiveLoadBalancingConfig = loadBalancingConfig.GetEffectiveLoadBalancingConfig(activeProfile);
                    var effectiveChannelsConfig = channelsConfig.GetEffectiveChannelsConfig(activeProfile);

                    var config = new RequestProcessorConfiguration
                    {
                        BasePartitions = effectivePartitioningConfig.BasePartitions == 0
                            ? Math.Max(Environment.ProcessorCount, effectivePartitioningConfig.MinPartitions)
                            : effectivePartitioningConfig.BasePartitions,
                        MaxQueueDepthPerPartition = effectivePartitioningConfig.MaxQueueDepthPerPartition,
                        EnableProcessingLogs = effectivePartitioningConfig.EnableProcessingLogs,
                        EnableDetailedMetrics = effectivePartitioningConfig.EnableDetailedMetrics,
                        RequestTimeout = TimeSpan.FromSeconds(effectivePartitioningConfig.RequestTimeoutSeconds)
                    };

                    logger.LogInformation($"[CONFIG] Active Performance Profile: {activeProfileName}");
                    logger.LogInformation($"[CONFIG] Effective BasePartitions: {config.BasePartitions}");
                    logger.LogInformation($"[CONFIG] Effective MaxQueueDepthPerPartition: {config.MaxQueueDepthPerPartition}");
                    logger.LogInformation($"[CONFIG] Effective RequestTimeout: {config.RequestTimeout.TotalSeconds}s");
                    logger.LogInformation($"[CONFIG] Circuit Breaker Error Threshold: {effectiveLoadBalancingConfig.CircuitBreaker.ErrorThresholdPercentage}%");

                    return new LoadBalancedPartitionedRequestProcessor(logger, config);
                });

                services.AddSingleton<IHttpRouter, HttpRouter>();
                services.AddSingleton<HttpRouter>();

                if (serverConfig.EnableRequestTracing)
                    services.AddSingleton<RequestTracingMiddleware>();
                services.AddSingleton<ConcurrencyThrottleMiddleware>();
                services.AddSingleton<CorsValidationMiddleware>();
                services.AddSingleton<ResponseCacheMiddleware>();
                services.AddSingleton<CompressionMiddleware>();
                services.AddSingleton<LoggingMiddleware>();
                services.AddSingleton<RateLimitingMiddleware>();
                services.AddSingleton<ApiKeyMiddleware>();
                services.AddSingleton<ServiceProviderMiddleware>();

                services.AddRouteHandlers();
                services.AddHostedService<HttpService.HttpTunnelService>();

                if (connStr != null)
                {
                    services.AddDatabasePool(ctx.Configuration, new FastApi_NetCore.Core.Data.Sql.SqlServerConnectionFactory(connStr));
                }

                configureAdditionalServices?.Invoke(services);

#if ENABLE_CPANEL
                services.Configure<CpanelConfig>(ctx.Configuration.GetSection("CpanelConfig"));
                services.AddSingleton<CpanelConfig>(sp =>
                {
                    var config = ctx.Configuration.GetSection("CpanelConfig").Get<CpanelConfig>();
                    return config ?? new CpanelConfig();
                });

                // Cpanel handler dependencies registered via DI (eliminates the `new` anti-pattern)
                var cpanelDataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core", "Cpanel", "Data");
                services.AddSingleton(cpanelDataPath);
                services.AddSingleton<ConcurrentQueue<CpanelEvent>>();
                services.AddSingleton(sp => new NotificationPublisher(sp.GetRequiredService<ILoggerService>(), 10000));
                services.AddSingleton(sp => new InMemoryNotificationChannel(10000));
                services.AddSingleton(sp => new NotificationDispatcher(
                    sp.GetRequiredService<NotificationPublisher>(),
                    sp.GetRequiredService<ILoggerService>()));
                services.AddSingleton<TrafficMetricsService>();

                services.AddSingleton<AuthHandler>();
                services.AddSingleton<StatusHandler>();
                services.AddSingleton<TenantHandler>();
                services.AddSingleton<ContractHandler>();
                services.AddSingleton<WafHandler>();
                services.AddSingleton<SettingsHandler>();
                services.AddSingleton<EventsHandler>();
                services.AddSingleton<NotificationsConfigHandler>();
                services.AddSingleton<TrafficHandler>();

                services.AddSingleton<CpanelService>(sp =>
                {
                    var config = sp.GetRequiredService<CpanelConfig>();
                    var logger = sp.GetRequiredService<ILoggerService>();
                    var tracer = sp.GetRequiredService<ITracer>();
                    var metrics = sp.GetRequiredService<IMetricsCollector>();
                    var serviceProvider = sp.GetRequiredService<IServiceProvider>();
                    return new CpanelService(config, logger, tracer, metrics, serviceProvider);
                });
#endif
            });

        if (useWindowsService)
            builder.UseWindowsService();

        return builder.Build();
    }

#if ENABLE_CPANEL
    private static async Task ShowStartupMenu(IHost host, ILoggerService logger, HttpService.HttpTunnelService apiService, CpanelService cpanelService)
    {
        var apiRunning = false;
        var cpanelRunning = false;

        while (true)
        {
            try { Console.Clear(); } catch { /* skip if no console */ }
            Console.WriteLine("╔════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║           FASTAPI NETCORE - SERVER CONTROL PANEL          ║");
            Console.WriteLine("╠════════════════════════════════════════════════════════════╣");
            Console.WriteLine("║  1. Iniciar API Server (puerto 15099)                      ║");
            Console.WriteLine("║  2. Detener API Server                                     ║");
            Console.WriteLine("║  3. Iniciar CPanel (puerto 15100)                          ║");
            Console.WriteLine("║  4. Detener CPanel                                         ║");
            Console.WriteLine("║  5. Iniciar ambos servidores                               ║");
            Console.WriteLine("║  6. Detener ambos servidores                              ║");
            Console.WriteLine("║  7. Iniciar todo y mantener corriendo                      ║");
            Console.WriteLine("║  0. Salir                                                  ║");
            Console.WriteLine("╠════════════════════════════════════════════════════════════╣");
            Console.WriteLine("║  Estado actual:                                            ║");
            Console.WriteLine($"║    API Server:   {(apiRunning ? "✓ CORRIENDO" : "  DETENIDO")}                     ║");
            Console.WriteLine($"║    CPanel:       {(cpanelRunning ? "✓ CORRIENDO" : "  DETENIDO")}                     ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
            Console.Write("\nSeleccione una opción: ");

            var key = Console.ReadKey(true);
            Console.WriteLine(key.KeyChar);

            try
            {
                switch (key.KeyChar)
                {
                    case '1':
                        if (!apiRunning)
                        {
                            await apiService.StartAsync(CancellationToken.None);
                            apiRunning = true;
                            logger.LogInformation("[MAIN] API Server iniciado en puerto 15099");
                        }
                        break;

                    case '2':
                        if (apiRunning)
                        {
                            await apiService.StopAsync(CancellationToken.None);
                            apiRunning = false;
                            logger.LogInformation("[MAIN] API Server detenido");
                        }
                        break;

                    case '3':
                        if (!cpanelRunning)
                        {
                            await cpanelService.StartAsync(CancellationToken.None);
                            cpanelRunning = true;
                            logger.LogInformation("[MAIN] CPanel iniciado en puerto 15100");
                        }
                        break;

                    case '4':
                        if (cpanelRunning)
                        {
                            await cpanelService.StopAsync(CancellationToken.None);
                            cpanelRunning = false;
                            logger.LogInformation("[MAIN] CPanel detenido");
                        }
                        break;

                    case '5':
                        if (!apiRunning)
                        {
                            await apiService.StartAsync(CancellationToken.None);
                            apiRunning = true;
                        }
                        if (!cpanelRunning)
                        {
                            await cpanelService.StartAsync(CancellationToken.None);
                            cpanelRunning = true;
                        }
                        logger.LogInformation("[MAIN] Ambos servidores iniciados");
                        break;

                    case '6':
                        if (apiRunning)
                        {
                            await apiService.StopAsync(CancellationToken.None);
                            apiRunning = false;
                        }
                        if (cpanelRunning)
                        {
                            await cpanelService.StopAsync(CancellationToken.None);
                            cpanelRunning = false;
                        }
                        logger.LogInformation("[MAIN] Ambos servidores detenidos");
                        break;

                    case '7':
                        if (!apiRunning)
                        {
                            await apiService.StartAsync(CancellationToken.None);
                            apiRunning = true;
                        }
                        if (!cpanelRunning)
                        {
                            await cpanelService.StartAsync(CancellationToken.None);
                            cpanelRunning = true;
                        }
                        logger.LogInformation("[MAIN] Servidores corriendo. Presione Ctrl+C para salir...");
                        await host.RunAsync();
                        return;

                    case '0':
                        if (apiRunning) await apiService.StopAsync(CancellationToken.None);
                        if (cpanelRunning) await cpanelService.StopAsync(CancellationToken.None);
                        logger.LogInformation("[MAIN] Saliendo...");
                        return;

                    default:
                        Console.WriteLine("Opción no válida");
                        await Task.Delay(1000);
                        break;
                }
            }
            catch (Exception ex)
            {
                logger.LogError($"[MAIN] Error: {ex.Message}");
                Console.WriteLine($"Error: {ex.Message}");
                await Task.Delay(2000);
            }
        }
    }
#endif

    private static async Task StartApiOnlyAsync(IHost host, ILoggerService logger, HttpService.HttpTunnelService apiService)
    {
        await apiService.StartAsync(CancellationToken.None);
        logger.LogInformation("[MAIN] API Server iniciado en puerto 15099");
        logger.LogInformation("[MAIN] Servidor corriendo. Presione Ctrl+C para salir...");
        await host.RunAsync();
    }

#if ENABLE_CPANEL
    private static async Task StartHeadlessAsync(IHost host, ILoggerService logger, HttpService.HttpTunnelService apiService, CpanelService cpanelService)
    {
        logger.LogInformation("[MAIN] Starting in headless mode...");

        await apiService.StartAsync(CancellationToken.None);
        logger.LogInformation("[MAIN] API Server iniciado en puerto 15099");

        await cpanelService.StartAsync(CancellationToken.None);
        logger.LogInformation("[MAIN] CPanel iniciado en puerto 15100");

        logger.LogInformation("[MAIN] Servidores corriendo. Presione Ctrl+C para salir...");
        await host.RunAsync();
    }
#endif

    private static void CheckConfiguration(IConfiguration configuration)
    {
        Console.WriteLine("=== CONFIGURATION DIAGNOSTICS ===");

        // Verificar las configuraciones cargadas
        var serverConfig = configuration.GetSection("ServerConfig").Get<ServerConfig>();
        if (serverConfig != null)
        {
            Console.WriteLine($"HttpPrefix: {serverConfig.HttpPrefix}");
            Console.WriteLine($"IsProduction: {serverConfig.IsProduction}");
            Console.WriteLine($"JwtSecretKey: {(string.IsNullOrEmpty(serverConfig.JwtSecretKey) ? "NOT SET" : "SET")}");
        }
        else
        {
            Console.WriteLine("ERROR: ServerConfig section not found!");
        }

        // Listar todos los proveedores de configuración
        Console.WriteLine("\nConfiguration providers:");
        foreach (var provider in ((IConfigurationRoot)configuration).Providers)
        {
            Console.WriteLine($"- {provider}");
        }

        Console.WriteLine("=================================");
    }
    public static class ConfigurationDiagnostics
    {
        public static void LogConfiguration(IConfiguration configuration, ILoggerService logger)
        {
            var serverConfig = configuration.GetSection("ServerConfig").Get<ServerConfig>() ?? new ServerConfig();

            logger.LogInformation("=== CONFIGURATION DIAGNOSTICS ===");
            logger.LogInformation($"Config file loaded from: {AppContext.BaseDirectory}");
            logger.LogInformation($"Environment: {Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}");
            logger.LogInformation($"HttpPrefix: {serverConfig.HttpPrefix}");
            logger.LogInformation($"IsProduction: {serverConfig.IsProduction}");
            logger.LogInformation($"IpWhitelist: [{string.Join(", ", serverConfig.IpWhitelist)}]");
            logger.LogInformation($"IpBlacklist: [{string.Join(", ", serverConfig.IpBlacklist)}]");

            logger.LogInformation("=================================");
        }
    }
}
