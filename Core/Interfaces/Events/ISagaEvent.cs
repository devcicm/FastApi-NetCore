namespace FastApi_NetCore.Core.Interfaces.Events
{
    public interface ISagaEvent : IEvent
    {
        string SagaId { get; }
        string CurrentState { get; }
        string? TargetState { get; }
        bool IsCompensation { get; }
    }

    public interface IDomainEvent : IEvent
    {
        string AggregateId { get; }
        string AggregateType { get; }
        int Version { get; }
    }
}
