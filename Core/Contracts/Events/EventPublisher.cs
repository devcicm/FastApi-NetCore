using FastApi_NetCore.Core.Interfaces.Events;
using System.Collections.Concurrent;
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
                    handlersList.Remove(handler);
                }
            }
        }

        public void Unsubscribe<T>(Func<T, Task> handler) where T : IEvent
        {
            if (_handlers.TryGetValue(typeof(T), out var handlersList))
            {
                lock (handlersList)
                {
                    handlersList.Remove(handler);
                }
            }
        }

        public EventPublisherStatistics GetStatistics()
        {
            return new EventPublisherStatistics
            {
                TotalEventsPublished = (int)Interlocked.Read(ref _totalEventsPublished),
                TotalSubscriptions = _totalSubscriptions,
                EventsInQueue = _eventChannel.Reader.Count,
                EventsByType = GetEventsByType(),
                LastEventTimestamp = _lastEventTimestamp,
                AverageProcessingTime = TimeSpan.Zero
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

        private async Task InvokeHandlerAsync(object handler, IEvent @event)
        {
            try
            {
                if (handler is IEventHandler<IEvent> typedHandler)
                {
                    await typedHandler.HandleAsync(@event).ConfigureAwait(false);
                }
                else if (handler is Func<IEvent, Task> typedFunc)
                {
                    await typedFunc(@event).ConfigureAwait(false);
                }
            }
            catch
            {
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
