namespace FastApi_NetCore.Core.Contracts.Data
{
    public sealed class PooledDbConnection : IDisposable
    {
        private readonly Action<PooledDbConnection>? _returnAction;
        private bool _disposed;

        public IDataConnection Connection { get; }
        public DateTime AcquiredAt { get; }
        public string ConnectionString { get; }
        public bool IsValid => !_disposed;

        internal PooledDbConnection(
            IDataConnection connection,
            Action<PooledDbConnection>? returnAction)
        {
            Connection = connection;
            ConnectionString = connection.ConnectionString;
            AcquiredAt = DateTime.UtcNow;
            _returnAction = returnAction;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _returnAction?.Invoke(this);
        }
    }
}
