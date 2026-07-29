namespace FastApi_NetCore.Core.Interfaces.Transport
{
    public interface IMessagePublisher<TMessage>
    {
        Task PublishAsync(TMessage message, CancellationToken cancellationToken = default);
        Task PublishAsync(TMessage message, MessagePublicationOptions options, CancellationToken cancellationToken = default);
    }

    public readonly struct MessagePublicationOptions
    {
        public string? CorrelationId { get; init; }
        public string? MessageId { get; init; }
        public DateTimeOffset? Expiration { get; init; }
        public int? Priority { get; init; }
        public IReadOnlyDictionary<string, string> Headers { get; init; }

        public static MessagePublicationOptions Default => new();
    }
}
