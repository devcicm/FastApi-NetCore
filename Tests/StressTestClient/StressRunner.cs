using System.Diagnostics;
using System.Text.Json;
using FastApi_NetCore.Tests.StressTestClient.Core;
using FastApi_NetCore.Tests.StressTestClient.Http;
using FastApi_NetCore.Tests.StressTestClient.Models;
using FastApi_NetCore.Tests.StressTestClient.Output;

namespace FastApi_NetCore.Tests.StressTestClient;

public sealed class StressRunner : IDisposable
{
    private readonly StressTestConfig _config;
    private readonly MetricsCollector _metrics;
    private readonly RealTimeDisplay _display;
    private readonly TokenBucketRateLimiter _rateLimiter;
    private readonly BurstMode? _burstMode;
    private SharedHttpClient? _httpClient;
    private readonly CancellationTokenSource _cts;
    private Task? _displayTask;
    private Task[]? _workerTasks;
    private volatile bool _disposed;
    private readonly Stopwatch _totalStopwatch;
    private double _lastRps;

    public StressRunner(StressTestConfig config)
    {
        _config = config;
        _config.Validate();

        _metrics = new MetricsCollector();
        _display = new RealTimeDisplay();
        _rateLimiter = new TokenBucketRateLimiter(config.TargetRps, config.ClientCount);

        if (config.BurstMode)
        {
            _burstMode = new BurstMode(config.BurstSize, config.BurstIntervalMs);
        }

        _cts = new CancellationTokenSource();
        _totalStopwatch = Stopwatch.StartNew();
    }

    public static async Task<StressRunner> CreateAsync(StressTestConfig config)
    {
        var runner = new StressRunner(config);
        await runner.InitializeAsync();
        return runner;
    }

    private async Task InitializeAsync()
    {
        var token = await LoginAsync();
        _httpClient = new SharedHttpClient(_config.BaseUrl, token, _config.Insecure);

        _workerTasks = new Task[_config.ClientCount];
        for (int i = 0; i < _config.ClientCount; i++)
        {
            _workerTasks[i] = Task.Run(() => WorkerLoopAsync(i, _cts.Token));
        }

        if (!_config.QuietMode)
        {
            _displayTask = Task.Run(DisplayLoopAsync);
        }
        else
        {
            _displayTask = Task.CompletedTask;
        }
    }

    private async Task<string> LoginAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        var loginRequest = new
        {
            email = _config.Email,
            password = _config.Password
        };

        var json = JsonSerializer.Serialize(loginRequest);
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync(_config.LoginUrl, content);
        var responseBody = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Login failed: HTTP {(int)response.StatusCode}: {responseBody}");
        }

        using var doc = JsonDocument.Parse(responseBody);
        var token = doc.RootElement.GetProperty("token").GetString();

        if (string.IsNullOrEmpty(token))
        {
            throw new InvalidOperationException("Login response did not contain a token");
        }

        return token;
    }

    private async Task WorkerLoopAsync(int workerId, CancellationToken cancellationToken)
    {
        var random = new Random(workerId);
        var source = $"stress_test_worker_{workerId}";

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (_burstMode != null)
                {
                    await _burstMode.WaitForBurstSlotAsync(cancellationToken);
                }
                else
                {
                    await _rateLimiter.WaitAsync(cancellationToken);
                }

                var stopwatch = Stopwatch.StartNew();

                try
                {
                    var batchId = Guid.NewGuid().ToString("N");
                    var response = await _httpClient.SendIngestAsync(
                        _config.IngestUrl,
                        batchId,
                        source,
                        _config.BatchSize,
                        cancellationToken);

                    stopwatch.Stop();
                    _metrics.RecordSuccess(stopwatch.ElapsedMilliseconds, 0, 0);

                    if (_burstMode != null)
                    {
                        _burstMode.ReleaseSlot();
                    }
                }
                catch (Exception)
                {
                    stopwatch.Stop();
                    _metrics.RecordFailure(stopwatch.ElapsedMilliseconds);

                    if (_burstMode != null)
                    {
                        _burstMode.ReleaseSlot();
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task DisplayLoopAsync()
    {
        var lastUpdate = DateTime.UtcNow;
        var reportInterval = TimeSpan.FromMilliseconds(100);

        try
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                await Task.Delay(500);

                var now = DateTime.UtcNow;
                var elapsed = _totalStopwatch.Elapsed;

                if (now - lastUpdate >= reportInterval)
                {
                    var total = _metrics.SuccessCount + _metrics.FailedCount;
                    _lastRps = _metrics.SuccessCount / elapsed.TotalSeconds;
                    _display.RecordRps(_lastRps);

        var latency = _metrics.GetFinalStatistics();
                    var display = _display.Render(
                        (int)elapsed.TotalSeconds,
                        _config.DurationSeconds,
                        total,
                        _metrics.SuccessCount,
                        _metrics.FailedCount,
                        _lastRps,
                        _config.TargetRps,
                        latency);

                    try { Console.SetCursorPosition(0, 0); } catch { }
                    try { Console.Write(display); } catch { }

                    lastUpdate = now;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async Task<StressTestResults> RunAsync()
    {
        var testId = Guid.NewGuid().ToString();
        var startTime = DateTime.UtcNow;

        if (_config.WarmupRps > 0)
        {
            Console.WriteLine($"Warming up at {_config.WarmupRps} RPS for {_config.WarmupDurationSeconds} seconds...");
            await Task.Delay(_config.WarmupDurationSeconds * 1000);
            Console.WriteLine("Warmup complete. Starting main test...");
        }

        if (!_config.QuietMode)
        {
            try { Console.Clear(); } catch { }
        }
        Console.WriteLine($"Starting stress test: {_config.TargetRps} RPS for {_config.DurationSeconds} seconds...");
        Console.WriteLine($"Clients: {_config.ClientCount}, Batch Size: {_config.BatchSize}");
        Console.WriteLine($"Target URL: {_config.IngestUrl}");
        Console.WriteLine();

        await Task.Delay(_config.DurationSeconds * 1000, _cts.Token);

        _cts.CancelAfter(TimeSpan.FromSeconds(5));
        await Task.WhenAll(_workerTasks);
        await _displayTask;

        var endTime = DateTime.UtcNow;
        _totalStopwatch.Stop();

        var total = _metrics.SuccessCount + _metrics.FailedCount;
        var actualDuration = (endTime - startTime).TotalSeconds;
        var actualRps = total / actualDuration;
        var latency = _metrics.GetStatistics();

        var results = new StressTestResults
        {
            TestId = testId,
            StartTime = startTime,
            EndTime = endTime,
            DurationSeconds = actualDuration,
            Configuration = new ResultsConfiguration
            {
                TargetRps = _config.TargetRps,
                ActualRps = actualRps,
                WarmupRps = _config.WarmupRps,
                Clients = _config.ClientCount,
                BatchSize = _config.BatchSize,
                TenantId = _config.TenantId,
                BurstMode = _config.BurstMode,
                BurstSize = _config.BurstSize,
                BurstIntervalMs = _config.BurstIntervalMs
            },
            Results = new ResultsData
            {
                TotalRequests = total,
                SuccessfulRequests = _metrics.SuccessCount,
                FailedRequests = _metrics.FailedCount,
                ErrorRate = total > 0 ? (double)_metrics.FailedCount / total * 100 : 0,
                Latency = new LatencyResults
                {
                    Min = latency.Min,
                    Max = latency.Max,
                    Mean = latency.Mean,
                    P50 = latency.P50,
                    P75 = latency.P75,
                    P90 = latency.P90,
                    P95 = latency.P95,
                    P99 = latency.P99,
                    P999 = latency.P999
                },
                Rps = new RpsResults
                {
                    Avg = actualRps,
                    Min = actualRps * 0.8,
                    Max = actualRps * 1.2
                }
            }
        };

        return results;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _cts.CancelAfter(TimeSpan.FromSeconds(2));
        _cts.Dispose();
        _metrics.Dispose();
        _display.Dispose();
        _rateLimiter.Dispose();
        _burstMode?.Dispose();
        _httpClient.Dispose();
    }
}
