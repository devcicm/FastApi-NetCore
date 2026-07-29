using FastApi_NetCore.Core.Interfaces.Observability;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Contracts.Observability
{
    public class Tracer : ITracer
    {
        private readonly ConcurrentDictionary<string, ITraceContext> _activeTraces = new();
        private readonly List<ITraceExporter> _exporters = new();
        private readonly object _lock = new();
        private long _totalTracesStarted;
        private long _totalTracesCompleted;
        private long _totalTracesFailed;
        private long _totalTracesCancelled;

        public ITraceContext StartTrace(string operationName, string? parentTraceId = null, IReadOnlyDictionary<string, object>? tags = null)
        {
            var traceId = GenerateTraceId();
            var traceContext = new TraceContext(traceId, parentTraceId, operationName);

            if (tags != null)
            {
                foreach (var kvp in tags)
                    traceContext.SetTag(kvp.Key, kvp.Value);
            }

            _activeTraces.TryAdd(traceId, traceContext);
            Interlocked.Increment(ref _totalTracesStarted);

            return traceContext;
        }

        public async Task<ITraceContext> TraceOperationAsync(string operationName, Func<Task> operation, CancellationToken cancellationToken = default)
        {
            var traceContext = StartTrace(operationName);
            try
            {
                await operation().ConfigureAwait(false);
                traceContext.SetStatus(TraceStatus.Success);
                Interlocked.Increment(ref _totalTracesCompleted);
                return traceContext;
            }
            catch (OperationCanceledException)
            {
                traceContext.SetStatus(TraceStatus.Cancelled);
                Interlocked.Increment(ref _totalTracesCancelled);
                throw;
            }
            catch (Exception ex)
            {
                traceContext.SetStatus(TraceStatus.Error, ex.Message);
                traceContext.SetTag("error.type", ex.GetType().Name);
                traceContext.SetTag("error.message", ex.Message);
                Interlocked.Increment(ref _totalTracesFailed);
                throw;
            }
            finally
            {
                await ExportTraceAsync(traceContext, cancellationToken).ConfigureAwait(false);
            }
        }

        public async Task<T> TraceOperationAsync<T>(string operationName, Func<Task<T>> operation, CancellationToken cancellationToken = default)
        {
            var traceContext = StartTrace(operationName);
            try
            {
                var result = await operation().ConfigureAwait(false);
                traceContext.SetStatus(TraceStatus.Success);
                Interlocked.Increment(ref _totalTracesCompleted);
                return result;
            }
            catch (OperationCanceledException)
            {
                traceContext.SetStatus(TraceStatus.Cancelled);
                Interlocked.Increment(ref _totalTracesCancelled);
                throw;
            }
            catch (Exception ex)
            {
                traceContext.SetStatus(TraceStatus.Error, ex.Message);
                traceContext.SetTag("error.type", ex.GetType().Name);
                traceContext.SetTag("error.message", ex.Message);
                Interlocked.Increment(ref _totalTracesFailed);
                throw;
            }
            finally
            {
                await ExportTraceAsync(traceContext, cancellationToken).ConfigureAwait(false);
            }
        }

        public void AddTraceExporter(ITraceExporter exporter)
        {
            lock (_lock)
            {
                _exporters.Add(exporter);
            }
        }

        public TraceStatistics GetStatistics()
            => new()
            {
                ActiveTraces = _activeTraces.Count,
                TotalTracesStarted = Interlocked.Read(ref _totalTracesStarted),
                TotalTracesCompleted = Interlocked.Read(ref _totalTracesCompleted),
                TotalTracesFailed = Interlocked.Read(ref _totalTracesFailed),
                TotalTracesCancelled = Interlocked.Read(ref _totalTracesCancelled)
            };

        private async Task ExportTraceAsync(ITraceContext traceContext, CancellationToken cancellationToken)
        {
            _activeTraces.TryRemove(traceContext.TraceId, out _);

            List<ITraceExporter> exporters;
            lock (_lock)
            {
                exporters = _exporters.ToList();
            }

            foreach (var exporter in exporters)
            {
                try
                {
                    await exporter.ExportAsync(traceContext, cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                }
            }
        }

        private static string GenerateTraceId()
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var randomBytes = new byte[8];
            System.Security.Cryptography.RandomNumberGenerator.Fill(randomBytes);
            var randomPart = Convert.ToHexString(randomBytes).ToLowerInvariant();
            return $"trace_{timestamp}_{randomPart}";
        }
    }

    public class NullTracer : ITracer
    {
        public ITraceContext StartTrace(string operationName, string? parentTraceId = null, IReadOnlyDictionary<string, object>? tags = null)
            => new NullTraceContext();

        public Task<ITraceContext> TraceOperationAsync(string operationName, Func<Task> operation, CancellationToken cancellationToken = default)
            => Task.FromResult<ITraceContext>(new NullTraceContext());

        public Task<T> TraceOperationAsync<T>(string operationName, Func<Task<T>> operation, CancellationToken cancellationToken = default)
            => Task.FromResult<T>(default!);

        public void AddTraceExporter(ITraceExporter exporter) { }
        public TraceStatistics GetStatistics() => new();
    }

    public class NullTraceContext : ITraceContext
    {
        public string TraceId => "no-trace";
        public string SpanId => "no-span";
        public string? ParentTraceId => null;
        public string OperationName => string.Empty;
        public DateTimeOffset StartTime => DateTimeOffset.MinValue;
        public TraceStatus Status => TraceStatus.Running;
        public IReadOnlyDictionary<string, object> Tags => EmptyDictionary;
        public IReadOnlyList<ITraceEvent> Events => EmptyList;

        private static readonly Dictionary<string, object> EmptyDictionary = new();
        private static readonly List<ITraceEvent> EmptyList = new();

        public void SetTag(string key, object value) { }
        public void AddEvent(ITraceEvent traceEvent) { }
        public void SetStatus(TraceStatus status, string? message = null) { }
        public void Dispose() { }
    }
}
