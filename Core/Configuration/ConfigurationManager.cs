using FastApi_NetCore.Features.Logging;
﻿// ConfigurationManager.cs - Versión corregida con búsqueda multi-ruta
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Utils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Reflection;

namespace FastApi_NetCore.Core.Configuration
{
    public class ConfigurationManager
    {
        private readonly IConfiguration _configuration;
        public IConfiguration Configuration => _configuration;

        private static readonly string[] ConfigSearchPaths = new[]
        {
            AppContext.BaseDirectory,
            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppContext.BaseDirectory,
            Environment.CurrentDirectory,
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", ".."))
        };

        public ConfigurationManager()
        {
            try
            {
                var builder = new ConfigurationBuilder();
                var configurationSource = string.Empty;
                var configurationPath = string.Empty;

                Console.WriteLine(ConsoleLogFormatter.FormatSystemStartup());

                var (foundPath, searchAttempts) = FindConfigFile("appsettings.json");

                if (foundPath != null)
                {
                    var baseDir = Path.GetDirectoryName(foundPath) ?? AppContext.BaseDirectory;
                    builder.SetBasePath(baseDir);
                    builder.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);

                    configurationSource = "PHYSICAL FILE";
                    configurationPath = foundPath;

                    var fileInfo = new FileInfo(foundPath);
                    Console.WriteLine(ConsoleLogFormatter.FormatConfigurationLoad(
                        configurationSource, foundPath, fileInfo.Length, fileInfo.LastWriteTime));
                }
                else
                {
                    Console.WriteLine("❌ CRITICAL: appsettings.json not found in any search path!");
                    Console.WriteLine("Searched locations:");
                    foreach (var path in searchAttempts)
                    {
                        Console.WriteLine($"  - {path}");
                    }
                    throw new FileNotFoundException(
                        $"Configuration file 'appsettings.json' not found. Searched: {string.Join(", ", searchAttempts)}");
                }

                builder.AddEnvironmentVariables();
                _configuration = builder.Build();

                Console.WriteLine("--------------------------------------------------");
                Console.WriteLine("🌍 Environment Variables: Enabled (overrides)");
                Console.WriteLine($"🏠 Working Directory: {Directory.GetCurrentDirectory()}");
                Console.WriteLine("==================================================");
                Console.WriteLine("");
            }
            catch (Exception ex)
            {
                Console.WriteLine("==================================================");
                Console.WriteLine("❌ CONFIGURATION ERROR");
                Console.WriteLine("==================================================");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"StackTrace: {ex.StackTrace}");
                Console.WriteLine("==================================================");
                Console.WriteLine("");
                throw;
            }
        }

        public ConfigurationManager(IConfiguration configuration)
        {
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        }

        private static (string? FoundPath, List<string> SearchedPaths) FindConfigFile(string fileName)
        {
            var searchedPaths = new List<string>();
            
            foreach (var basePath in ConfigSearchPaths)
            {
                if (string.IsNullOrEmpty(basePath)) continue;
                
                var fullPath = Path.Combine(basePath, fileName);
                searchedPaths.Add(fullPath);
                
                if (File.Exists(fullPath))
                {
                    return (fullPath, searchedPaths);
                }
            }
            
            return (null, searchedPaths);
        }

        public void ConfigureServices(IServiceCollection services)
        {
            ConfigureServices(services, _configuration);
        }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            var config = configuration ?? _configuration;

            services.Configure<ServerConfig>(config.GetSection("ServerConfig"));
            services.Configure<RateLimitConfig>(config.GetSection("RateLimitConfig"));
            services.Configure<ApiKeyConfig>(config.GetSection("ApiKeyConfig"));
            services.Configure<UsersConfig>(config.GetSection("UsersConfig"));
            services.Configure<DemoConfig>(config.GetSection("DemoConfig"));
            services.Configure<CredentialConfig>(config.GetSection("CredentialConfig"));

            services.AddSingleton<ILoggerService>(provider =>
            {
                var serverConfig = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerConfig>>();
                return new PartitionedAsyncLoggerService(serverConfig,
                    partitionCount: 6,
                    channelCapacity: 1500);
            });

            services.AddSingleton<ConfigurationManager>(sp => this);
        }

        public T GetSection<T>(string sectionName) where T : new()
        {
            var section = new T();
            _configuration.GetSection(sectionName).Bind(section);
            return section;
        }

        public ServerConfig GetServerConfig()
        {
            return GetSection<ServerConfig>("ServerConfig");
        }

        public RateLimitConfig GetRateLimitConfig()
        {
            return GetSection<RateLimitConfig>("RateLimitConfig");
        }

        public ApiKeyConfig GetApiKeyConfig()
        {
            return GetSection<ApiKeyConfig>("ApiKeyConfig");
        }

        public DemoConfig GetDemoConfig()
        {
            return GetSection<DemoConfig>("DemoConfig");
        }

        public UsersConfig GetUsersConfig()
        {
            return GetSection<UsersConfig>("UsersConfig");
        }

        // Método para verificar si la configuración se está cargando correctamente
        public string GetConfigSourceInfo()
        {
            try
            {
                var serverConfig = GetServerConfig();
                return $"Config loaded from file. IsProduction: {serverConfig.IsProduction}, HttpPrefix: {serverConfig.HttpPrefix}";
            }
            catch (Exception ex)
            {
                return $"Error accessing config: {ex.Message}";
            }
        }
    }
}