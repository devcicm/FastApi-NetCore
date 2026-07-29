using System.Text;

namespace FastApi_NetCore.Tests.StressTestClient.Core;

public sealed class RealTimeDisplay : IDisposable
{
    private readonly int _width;
    private readonly int _height;
    private readonly Queue<double> _rpsHistory;
    private readonly int _maxHistory;
    private readonly object _lock = new();
    private volatile bool _disposed;

    public RealTimeDisplay(int width = 60, int height = 10, int maxHistory = 60)
    {
        _width = width;
        _height = height;
        _maxHistory = maxHistory;
        _rpsHistory = new Queue<double>(maxHistory);
    }

    public void RecordRps(double rps)
    {
        lock (_lock)
        {
            _rpsHistory.Enqueue(rps);
            if (_rpsHistory.Count > _maxHistory)
            {
                _rpsHistory.Dequeue();
            }
        }
    }

    public string Render(int elapsedSeconds, int totalSeconds, long totalRequests, long success, long failed, double currentRps, double targetRps, LatencyStatistics? latency)
    {
        lock (_lock)
        {
            var sb = new StringBuilder();
            var progress = totalSeconds > 0 ? (double)elapsedSeconds / totalSeconds : 0;
            var progressBar = RenderProgressBar(progress);
            var graph = RenderGraph();

            var errorRate = totalRequests > 0 ? (double)failed / totalRequests * 100 : 0;
            var rpsDiff = targetRps > 0 ? (currentRps - targetRps) / targetRps * 100 : 0;
            var diffSign = rpsDiff >= 0 ? "+" : "";

            sb.AppendLine("╔══════════════════════════════════════════════════════════════════╗");
            sb.AppendLine($"║           STRESS TEST - {targetRps:N0} RPS TARGET".PadRight(67) + "║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════╣");
            sb.AppendLine($"║  {elapsedSeconds}s / {totalSeconds}s {progressBar} {(int)(progress * 100)}%".PadRight(67) + "║");
            sb.AppendLine($"║  Requests: {totalRequests:N0} | OK: {success:N0} | FAIL: {failed:N0} | Error: {errorRate:F2}%".PadRight(67) + "║");
            sb.AppendLine($"║  RPS: {currentRps:N0} | Target: {targetRps:N0} | {diffSign}{rpsDiff:F2}%".PadRight(67) + "║");

            if (latency != null && latency.Count > 0)
            {
                sb.AppendLine("╠══════════════════════════════════════════════════════════════════╣");
                sb.AppendLine($"║  LATENCY".PadRight(67) + "║");
                sb.AppendLine($"║  Mean: {latency.Mean:F2}ms | P50: {latency.P50:F2}ms | P95: {latency.P95:F2}ms | P99: {latency.P99:F2}ms".PadRight(67) + "║");
            }

            sb.AppendLine("╠══════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║  LIVE GRAPH (RPS over time)".PadRight(67) + "║");
            sb.AppendLine("║" + graph.Replace("\n", "\n║") + "║");
            sb.AppendLine("╚══════════════════════════════════════════════════════════════════╝");

            return sb.ToString();
        }
    }

    private string RenderProgressBar(double progress)
    {
        var barWidth = 30;
        var filled = (int)(progress * barWidth);
        var empty = barWidth - filled;

        return $"[{new string('█', filled)}{new string('░', empty)}]";
    }

    private string RenderGraph()
    {
        if (_rpsHistory.Count < 2)
        {
            return new string('─', _width);
        }

        var values = _rpsHistory.ToArray();
        var maxRps = values.Max();
        var minRps = values.Min();
        var range = maxRps - minRps;
        if (range < 1) range = 1;

        var graphLines = new string[_height];
        for (int i = 0; i < _height; i++)
        {
            graphLines[i] = new string(' ', _width);
        }

        for (int x = 0; x < values.Length; x++)
        {
            var normalizedValue = (values[x] - minRps) / range;
            var y = _height - 1 - (int)(normalizedValue * (_height - 1));
            y = Math.Clamp(y, 0, _height - 1);

            var charArray = graphLines[y].ToCharArray();
            charArray[x] = '█';
            graphLines[y] = new string(charArray);
        }

        var sb = new StringBuilder();
        for (int i = 0; i < _height; i++)
        {
            var line = graphLines[i];
            if (i == 0)
                sb.AppendLine($" {maxRps:N0} ┤{line}│");
            else if (i == _height - 1)
                sb.AppendLine($"   0 ┤{line}│");
            else
                sb.AppendLine($"     ┤{line}│");
        }

        return sb.ToString();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _rpsHistory.Clear();
    }
}
