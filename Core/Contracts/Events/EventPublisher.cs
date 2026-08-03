using FastApi_NetCore.Core.Interfaces.Events;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Channels;

namespace FastApi_NetCore.Core.Contracts.Events
{
    public class EventPublisher : IEventPublisher, IDisposable
    {
        private readonly ConcurrentDictionary<Type, List<object>> _handlers = new();
        private readonly Channel<IEvent> _eventChannel;
        private readonly ChannelWriter<IEvent> _eventWriter;
        private readonly CancellationTokenSource _cts = new();
        private long _totalEventsPublished;
        private int _totalSubscriptions;
        private DateTimeOffset? _lastEventTimestamp;
        private long _totalProcessingTimeTicks;

        public EventPublisher()
        {
            var options = new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            };
            _eventChannel = Channel.CreateBounded<IEvent>(options);
            _eventWriter = _eventChannel.Writer;
            _ = ProcessEventsAsync(_cts.Token);
        }

        public Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default) where T : IEvent
        {
            if (@event == null) throw new ArgumentNullException(nameof(@event));

            Interlocked.Increment(ref _totalEventsPublished);
            _lastEventTimestamp = DateTimeOffset.UtcNow;
            return _eventWriter.WriteAsync(@event, cancellationToken).AsTask();
        }

        public void Subscribe<T>(IEventHandler<T> handler) where T : IEvent
        {
            var handlersList = _handlers.GetOrAdd(typeof(T), _ => new List<object>());
            lock (handlersList)
            {
                handlersList.Add(handler);
                Interlocked.Increment(ref _totalSubscriptions);
            }
        }

        public void Subscribe<T>(Func<T, Task> handler) where T : IEvent
        {
            var handlersList = _handlers.GetOrAdd(typeof(T), _ => new List<object>());
            lock (handlersList)
            {
                handlersList.Add(handler);
                Interlocked.Increment(ref _totalSubscriptions);
            }
        }

        public void Unsubscribe<T>(IEventHandler<T> handler) where T : IEvent
        {
            if (_handlers.TryGetValue(typeof(T), out var handlersList))
            {
                lock (handlersList)
                {
                    if (handlersList.Remove(handler))
                    {
                        Interlocked.Decrement(ref _totalSubscriptions);
                    }
                }
            }
        }

        public void Unsubscribe<T>(Func<T, Task> handler) where T : IEvent
        {
            if (_handlers.TryGetValue(typeof(T), out var handlersList))
            {
                lock (handlersList)
                {
                    if (handlersList.Remove(handler))
                    {
                        Interlocked.Decrement(ref _totalSubscriptions);
                    }
                }
            }
        }

        public EventPublisherStatistics GetStatistics()
        {
            var totalEvents = Interlocked.Read(ref _totalEventsPublished);
            var avgMs = totalEvents > 0 ? TimeSpan.FromTicks(Interlocked.Read(ref _totalProcessingTimeTicks) / totalEvents).TotalMilliseconds : 0;

            return new EventPublisherStatistics
            {
                TotalEventsPublished = (int)totalEvents,
                TotalSubscriptions = _totalSubscriptions,
                EventsInQueue = _eventChannel.Reader.Count,
                EventsByType = GetEventsByType(),
                LastEventTimestamp = _lastEventTimestamp,
                AverageProcessingTime = TimeSpan.FromMilliseconds(avgMs)
            };
        }

        private async Task ProcessEventsAsync(CancellationToken cancellationToken)
        {
            try
            {
                await foreach (var @event in _eventChannel.Reader.ReadAllAsync(cancellationToken))
                {
                    await ProcessEventAsync(@event);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task ProcessEventAsync(IEvent @event)
        {
            var eventType = @event.GetType();
            var stopwatch = Stopwatch.StartNew();

            try
            {
                if (!_handlers.TryGetValue(eventType, out var handlersList))
                    return;

                List<object> handlersCopy;
                lock (handlersList)
                {
                    handlersCopy = handlersList.ToList();
                }

                var tasks = handlersCopy.Select(h => InvokeHandlerAsync(h, @event));
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            finally
            {
                stopwatch.Stop();
                Interlocked.Add(ref _totalProcessingTimeTicks, stopwatch.ElapsedTicks);
            }
        }

        private async Task InvokeHandlerAsync(object handler, IEvent @event)
        {
            try
            {
                var handlerType = handler.GetType();

                var handlerInterface = handlerType.GetInterface("IEventHandler`1");
                if (handlerInterface != null)
                {
                    var eventTypeArg = handlerInterface.GetGenericArguments()[0];
                    var handleMethod = handlerType.GetMethod("HandleAsync");

                    if (handleMethod != null)
                    {
                        var result = handleMethod.Invoke(handler, new object[] { @event, CancellationToken.None });
                        if (result is Task task)
                        {
                            await task.ConfigureAwait(false);
                        }
                        return;
                    }
                }

                if (handler is Func<IEvent, Task> typedFunc)
                {
                    await typedFunc(@event).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[EVENT-PUBLISHER] Handler invocation failed: {ex.Message}");
            }
        }

        private Dictionary<string, int> GetEventsByType()
        {
            var result = new Dictionary<string, int>();
            foreach (var kvp in _handlers)
            {
                lock (kvp.Value)
                {
                    result[kvp.Key.Name] = kvp.Value.Count;
                }
            }
            return result;
        }

        public void Dispose()
        {
            _cts.Cancel();
            _eventWriter.Complete();
        }
    }
}
