namespace FastApi_NetCore.Core.Contracts.Data
{
    public interface IDataConnection : IAsyncDisposable
    {
        bool IsOpen { get; }
        string ConnectionString { get; }
        Task OpenAsync(CancellationToken ct = default);
        void Close();
        IDbCommand CreateCommand(string commandText);
    }

    public interface IDbCommand : IAsyncDisposable
    {
        string CommandText { get; }
        IDataConnection Connection { get; }
        void AddParameter(string name, object value);
        Task<int> ExecuteNonQueryAsync(CancellationToken ct = default);
        Task<object?> ExecuteScalarAsync(CancellationToken ct = default);
    }
}
