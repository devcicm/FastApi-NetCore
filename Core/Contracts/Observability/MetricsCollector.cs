using FastApi_NetCore.Core.Interfaces.Observability;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace FastApi_NetCore.Core.Contracts.Observability
{
    public class MetricsCollector : IMetricsCollector
    {
        private readonly ConcurrentDictionary<string, long> _counters = new();
        private readonly ConcurrentDictionary<string, double> _gauges = new();
        private readonly ConcurrentDictionary<string, HistogramData> _histograms = new();
        private readonly ConcurrentDictionary<string, List<double>> _histogramValues = new();
        private readonly object _lock = new();

        public void IncrementCounter(string name, double value = 1, params KeyValuePair<string, object?>[] tags)
        {
            var key = NormalizeKey(name, tags);
            _counters.AddOrUpdate(key, (long)value, (_, v) => v + (long)value);
        }

        public void SetGauge(string name, double value, params KeyValuePair<string, object?>[] tags)
        {
            var key = NormalizeKey(name, tags);
            _gauges[key] = value;
        }

        public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags)
        {
            var key = NormalizeKey(name, tags);
            _histogramValues.AddOrUpdate(key, _ => new List<double> { value }, (_, list) =>
            {
                lock (_lock)
                {
                    list.Add(value);
                    if (list.Count > 10000)
                        list.RemoveAt(0);
                }
                return list;
            });
        }

        public IDisposable StartTimer(string name, params KeyValuePair<string, object?>[] tags)
            => new TimerScope(this, name, tags);

        public MetricSnapshot GetSnapshot()
        {
            var histogramSnapshots = new Dictionary<string, HistogramData>();
            foreach (var kvp in _histogramValues)
            {
                List<double> values;
                lock (_lock)
                {
                    values = kvp.Value.ToList();
                }
                histogramSnapshots[kvp.Key] = CalculateHistogramData(values);
            }

            return new MetricSnapshot
            {
                CapturedAt = DateTime.UtcNow,
                Counters = _counters.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
                Gauges = _gauges.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
                Histograms = histogramSnapshots
            };
        }

        internal void RecordDuration(string name, double durationMs, params KeyValuePair<string, object?>[] tags)
        {
            RecordHistogram(name, durationMs, tags);
        }

        private static string NormalizeKey(string name, KeyValuePair<string, object?>[] tags)
        {
            if (tags.Length == 0)
                return name;

            var sortedTags = tags.OrderBy(t => t.Key).Select(t => $"{t.Key}={t.Value}");
            return $"{name}[{string.Join(",", sortedTags)}]";
        }

        private static HistogramData CalculateHistogramData(List<double> values)
        {
            if (values.Count == 0)
                return new HistogramData { Count = 0 };

            values.Sort();
            var sum = values.Sum();
            var count = values.Count;

            return new HistogramData
            {
                Count = count,
                Sum = sum,
                Min = values[0],
                Max = values[count - 1],
                Mean = sum / count,
                Percentile95 = values[(int)(count * 0.95)],
                Percentile99 = values[(int)(count * 0.99)]
            };
        }

        private class TimerScope : IDisposable
        {
            private readonly MetricsCollector _collector;
            private readonly string _name;
            private readonly KeyValuePair<string, object?>[] _tags;
            private readonly Stopwatch _stopwatch;

            public TimerScope(MetricsCollector collector, string name, KeyValuePair<string, object?>[] tags)
            {
                _collector = collector;
                _name = name;
                _tags = tags;
                _stopwatch = Stopwatch.StartNew();
            }

            public void Dispose()
            {
                _stopwatch.Stop();
                _collector.RecordDuration(_name, _stopwatch.Elapsed.TotalMilliseconds, _tags);
            }
        }
    }

    public class NullMetricsCollector : IMetricsCollector
    {
        public void IncrementCounter(string name, double value = 1, params KeyValuePair<string, object?>[] tags) { }
        public void SetGauge(string name, double value, params KeyValuePair<string, object?>[] tags) { }
        public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags) { }
        public IDisposable StartTimer(string name, params KeyValuePair<string, object?>[] tags) => NullDisposable.Instance;
        public MetricSnapshot GetSnapshot() => new();

        private class NullDisposable : IDisposable
        {
            public static readonly NullDisposable Instance = new();
            public void Dispose() { }
        }
    }
}
