

using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Reflection;


namespace FastApi_NetCore.Features.Routing
{
    public static class RouteServiceCollectionExtensions
    {
        public static IServiceCollection AddRouteHandlers(this IServiceCollection services)
        {
            services.AddSingleton<IHttpRouter, HttpRouter>();

            var handlerTypes = FindAllHandlerTypes();

            foreach (var handlerType in handlerTypes)
                services.AddSingleton(handlerType);

            // Add policy conflict validator
            services.AddSingleton<PolicyConflictValidator>();

            services.AddHostedService<RouteRegistrationInitializer>();
            return services;
        }

        internal static IEnumerable<Type> FindAllHandlerTypes()
        {
            var types = new List<Type>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[]? loadedTypes = null;
                try
                {
                    loadedTypes = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    loadedTypes = ex.Types.Where(t => t != null).ToArray();
                }
                catch
                {
                    continue;
                }

                if (loadedTypes == null) continue;

                foreach (var t in loadedTypes)
                {
                    if (t != null && t.IsClass && !t.IsAbstract && IsHandlerType(t))
                        types.Add(t);
                }
            }
            return types;
        }

        private static bool IsHandlerType(Type t)
        {
            // HTTP handlers have methods with RouteConfigurationAttribute
            var hasRouteConfig = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                                   .Any(m => m.GetCustomAttribute<RouteConfigurationAttribute>() != null);
            if (hasRouteConfig) return true;

            // WebSocket handlers have WebSocketAttribute
            var hasWebSocket = t.GetCustomAttribute<WebSocketAttribute>() != null;
            if (hasWebSocket) return true;

            // SSE handlers have SseAttribute
            var hasSse = t.GetCustomAttribute<SseAttribute>() != null;
            if (hasSse) return true;

            return false;
        }
    }

    public class RouteRegistrationInitializer : IHostedService
    {
        private readonly IServiceProvider _provider;
        private readonly IHttpRouter _router;

        public RouteRegistrationInitializer(IServiceProvider provider, IHttpRouter router)
        {
            _provider = provider;
            _router = router;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            Console.WriteLine("[RouteReg] RouteRegistrationInitializer starting...");
            Console.WriteLine($"[RouteReg] Loaded assemblies: {string.Join(", ", AppDomain.CurrentDomain.GetAssemblies().Select(a => a.FullName.Split(',')[0]))}");

            using var scope = _provider.CreateScope();

            var policyResolver = scope.ServiceProvider.GetRequiredService<HierarchicalPolicyResolver>();
            policyResolver.ApplyHierarchicalPolicies();

            var handlerTypes = RouteServiceCollectionExtensions.FindAllHandlerTypes().ToList();
            Console.WriteLine($"[RouteReg] Found {handlerTypes.Count} handler types:");
            foreach (var ht in handlerTypes)
                Console.WriteLine($"[RouteReg]   - {ht.FullName}");

            foreach (var handlerType in handlerTypes)
            {
                var instance = scope.ServiceProvider.GetRequiredService(handlerType);
                if (_router is HttpRouter httpRouter)
                {
                    httpRouter.AutoRegisterRoutes(instance);
                    httpRouter.AutoRegisterStreamingRoutes(instance);
                }
            }
            Console.WriteLine("[RouteReg] Route registration completed.");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}