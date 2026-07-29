namespace FastApi_NetCore.Core.Interfaces.Events
{
    public interface IEventHandler<in T> where T : IEvent
    {
        Task HandleAsync(T @event, CancellationToken cancellationToken = default);
    }
}
