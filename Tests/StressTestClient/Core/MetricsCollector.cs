using System.Threading.Channels;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Tests.StressTestClient.Core;

public sealed class MetricsCollector : IDisposable
{
    private readonly Channel<long> _latencyChannel;
    private readonly ConcurrentBag<long> _latencies;
    private readonly CancellationTokenSource _processingCts;
    private readonly Task _processingTask;
    private volatile bool _disposed;
    private long _successCount;
    private long _failedCount;
    private long _totalBytesIn;
    private long _totalBytesOut;

    public long SuccessCount => Interlocked.Read(ref _successCount);
    public long FailedCount => Interlocked.Read(ref _failedCount);
    public long TotalBytesIn => Interlocked.Read(ref _totalBytesIn);
    public long TotalBytesOut => Interlocked.Read(ref _totalBytesOut);

    public MetricsCollector()
    {
        _latencies = new ConcurrentBag<long>();
        _latencyChannel = Channel.CreateBounded<long>(new BoundedChannelOptions(100000)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });

        _processingCts = new CancellationTokenSource();
        _processingTask = Task.Run(ProcessLatencies);
    }

    private async Task ProcessLatencies()
    {
        try
        {
            await foreach (var latencyMs in _latencyChannel.Reader.ReadAllAsync(_processingCts.Token))
            {
                _latencies.Add(latencyMs);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void RecordSuccess(long latencyMs, int bytesIn = 0, int bytesOut = 0)
    {
        Interlocked.Increment(ref _successCount);
        Interlocked.Add(ref _totalBytesIn, bytesIn);
        Interlocked.Add(ref _totalBytesOut, bytesOut);
        _latencyChannel.Writer.TryWrite(latencyMs);
    }

    public void RecordFailure(long latencyMs)
    {
        Interlocked.Increment(ref _failedCount);
        _latencyChannel.Writer.TryWrite(latencyMs);
    }

    public LatencyStatistics GetStatistics()
    {
        var stats = new LatencyStatistics();
        var list = _latencies.ToArray();

        if (list.Length > 0)
        {
            Array.Sort(list);
            stats.Count = list.Length;
            stats.Min = list[0];
            stats.Max = list[^1];
            stats.Mean = list.Average();
            stats.P50 = list[list.Length * 50 / 100];
            stats.P75 = list[list.Length * 75 / 100];
            stats.P90 = list[list.Length * 90 / 100];
            stats.P95 = list[list.Length * 95 / 100];
            stats.P99 = list[list.Length * 99 / 100];
            stats.P999 = list[list.Length * 999 / 1000];
        }

        return stats;
    }

    public LatencyStatistics GetFinalStatistics()
    {
        _latencyChannel.Writer.TryComplete();
        try { _processingTask.Wait(TimeSpan.FromSeconds(5)); } catch { }
        return GetStatistics();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _latencyChannel.Writer.TryComplete();
        _processingCts.CancelAfter(TimeSpan.FromSeconds(2));
        try { _processingTask.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _processingCts.Dispose();
    }
}

public sealed class LatencyStatistics
{
    public long Count { get; set; }
    public long Min { get; set; }
    public long Max { get; set; }
    public double Mean { get; set; }
    public double P50 { get; set; }
    public double P75 { get; set; }
    public double P90 { get; set; }
    public double P95 { get; set; }
    public double P99 { get; set; }
    public double P999 { get; set; }
}
