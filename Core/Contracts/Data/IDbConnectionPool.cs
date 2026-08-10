namespace FastApi_NetCore.Core.Contracts.Data
{
    public interface IDbConnectionPool : IDisposable
    {
        Task<PooledDbConnection> AcquireAsync(CancellationToken cancellationToken = default);
        Task<T> ExecuteAsync<T>(Func<PooledDbConnection, Task<T>> operation, CancellationToken cancellationToken = default);
        DbConnectionStatistics GetStatistics();
    }
}
