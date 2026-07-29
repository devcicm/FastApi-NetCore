namespace FastApi_NetCore.Core.Interfaces.Events
{
    public interface IEventPublisher
    {
        Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default) where T : IEvent;
        void Subscribe<T>(IEventHandler<T> handler) where T : IEvent;
        void Subscribe<T>(Func<T, Task> handler) where T : IEvent;
        void Unsubscribe<T>(IEventHandler<T> handler) where T : IEvent;
        void Unsubscribe<T>(Func<T, Task> handler) where T : IEvent;
        EventPublisherStatistics GetStatistics();
    }

    public readonly struct EventPublisherStatistics
    {
        public int TotalEventsPublished { get; init; }
        public int TotalSubscriptions { get; init; }
        public int EventsInQueue { get; init; }
        public IReadOnlyDictionary<string, int> EventsByType { get; init; }
        public DateTimeOffset? LastEventTimestamp { get; init; }
        public TimeSpan AverageProcessingTime { get; init; }
    }
}
