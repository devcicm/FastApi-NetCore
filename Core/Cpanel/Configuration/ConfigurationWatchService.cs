using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Configuration
{
    public interface IConfigurationReloader
    {
        string SectionName { get; }
        Task ReloadAsync(string section, string configPath);
    }

    public class ConfigurationWatchService : IDisposable
    {
        private readonly ILoggerService _logger;
        private readonly string _configPath;
        private readonly ConcurrentDictionary<string, FileSystemWatcher> _watchers;
        private readonly ConcurrentDictionary<string, DateTime> _lastModified;
        private readonly ConcurrentQueue<ConfigReloadEvent> _reloadEvents;
        private readonly ConcurrentDictionary<string, IConfigurationReloader> _reloaders;
        private readonly TimeSpan _debounceInterval;
        private CancellationTokenSource? _cts;

        public ConfigurationWatchService(ILoggerService logger, string configPath)
        {
            _logger = logger;
            _configPath = configPath;
            _watchers = new ConcurrentDictionary<string, FileSystemWatcher>();
            _lastModified = new ConcurrentDictionary<string, DateTime>();
            _reloadEvents = new ConcurrentQueue<ConfigReloadEvent>();
            _reloaders = new ConcurrentDictionary<string, IConfigurationReloader>();
            _debounceInterval = TimeSpan.FromMilliseconds(500);
        }

        public void RegisterReloader(IConfigurationReloader reloader)
        {
            _reloaders[reloader.SectionName] = reloader;
            _logger.LogInformation($"[CONFIG-WATCH] Registered reloader for section: {reloader.SectionName}");
        }

        public void Start()
        {
            _cts = new CancellationTokenSource();
            Task.Run(() => MonitorLoop(_cts.Token));
            _logger.LogInformation($"[CONFIG-WATCH] Started watching: {_configPath}");
        }

        public void Stop()
        {
            _cts?.Cancel();
            foreach (var watcher in _watchers.Values)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            _watchers.Clear();
            _logger.LogInformation("[CONFIG-WATCH] Stopped");
        }

        private async Task MonitorLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(1000, ct);

                foreach (var section in _reloaders.Keys)
                {
                    var filePath = Path.Combine(_configPath, $"{section}.json");
                    if (File.Exists(filePath))
                    {
                        var lastWrite = File.GetLastWriteTimeUtc(filePath);
                        if (_lastModified.TryGetValue(section, out var prevLastModified))
                        {
                            if (lastWrite > prevLastModified)
                            {
                                var timeSinceLastEvent = DateTime.UtcNow - prevLastModified;
                                if (timeSinceLastEvent > _debounceInterval)
                                {
                                    await TriggerReloadAsync(section, filePath);
                                    _lastModified[section] = lastWrite;
                                }
                            }
                        }
                        else
                        {
                            _lastModified[section] = lastWrite;
                        }
                    }
                }
            }
        }

        private async Task TriggerReloadAsync(string section, string configPath)
        {
            try
            {
                _logger.LogInformation($"[CONFIG-WATCH] Detected change in section: {section}");

                if (_reloaders.TryGetValue(section, out var reloader))
                {
                    await reloader.ReloadAsync(section, configPath);
                }

                _reloadEvents.Enqueue(new ConfigReloadEvent
                {
                    Section = section,
                    Timestamp = DateTime.UtcNow,
                    Success = true
                });

                _logger.LogInformation($"[CONFIG-WATCH] Reloaded section: {section}");
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CONFIG-WATCH] Error reloading section {section}: {ex.Message}");

                _reloadEvents.Enqueue(new ConfigReloadEvent
                {
                    Section = section,
                    Timestamp = DateTime.UtcNow,
                    Success = false,
                    Error = ex.Message
                });
            }
        }

        public ConfigReloadEvent? DequeueEvent()
        {
            _reloadEvents.TryDequeue(out var evt);
            return evt;
        }

        public void Dispose()
        {
            Stop();
            _cts?.Dispose();
        }
    }

    public class ConfigReloadEvent
    {
        public string Section { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public bool Success { get; set; }
        public string? Error { get; set; }
    }
}
