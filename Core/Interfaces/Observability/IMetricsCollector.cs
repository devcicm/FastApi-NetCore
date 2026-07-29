namespace FastApi_NetCore.Core.Interfaces.Observability
{
    public interface IMetricsCollector
    {
        void IncrementCounter(string name, double value = 1, params KeyValuePair<string, object?>[] tags);
        void SetGauge(string name, double value, params KeyValuePair<string, object?>[] tags);
        void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags);
        IDisposable StartTimer(string name, params KeyValuePair<string, object?>[] tags);
        MetricSnapshot GetSnapshot();
    }

    public readonly struct MetricSnapshot
    {
        public DateTime CapturedAt { get; init; }
        public IReadOnlyDictionary<string, long> Counters { get; init; }
        public IReadOnlyDictionary<string, double> Gauges { get; init; }
        public IReadOnlyDictionary<string, HistogramData> Histograms { get; init; }
    }

    public readonly struct HistogramData
    {
        public long Count { get; init; }
        public double Sum { get; init; }
        public double Min { get; init; }
        public double Max { get; init; }
        public double Mean { get; init; }
        public double Percentile95 { get; init; }
        public double Percentile99 { get; init; }
    }
}
