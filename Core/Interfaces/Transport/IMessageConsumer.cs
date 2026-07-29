namespace FastApi_NetCore.Core.Interfaces.Transport
{
    public interface IMessageConsumer<TMessage>
    {
        IAsyncEnumerable<TMessage> ConsumeAsync(CancellationToken cancellationToken = default);
        Task AcknowledgeAsync(MessageReceipt receipt, CancellationToken cancellationToken = default);
        Task NegativeAcknowledgeAsync(MessageReceipt receipt, string? reason = null, CancellationToken cancellationToken = default);
    }

    public readonly struct MessageReceipt
    {
        public string MessageId { get; init; }
        public DateTimeOffset ReceivedAt { get; init; }
        public int DeliveryCount { get; init; }
    }
}
