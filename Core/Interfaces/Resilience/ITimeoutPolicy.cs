namespace FastApi_NetCore.Core.Interfaces.Resilience
{
    public interface ITimeoutPolicy
    {
        string Name { get; }
        TimeSpan DefaultTimeout { get; }
        Task<T> ExecuteAsync<T>(Func<Task<T>> action, TimeSpan? timeout = null, CancellationToken cancellationToken = default);
        Task ExecuteAsync(Func<Task> action, TimeSpan? timeout = null, CancellationToken cancellationToken = default);
    }
}
