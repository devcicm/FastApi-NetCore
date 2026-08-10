using FastApi_NetCore.Core.Contracts.Data;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Tests.Unit.Pooling
{
    internal sealed class InMemoryDataConnection : IDataConnection
    {
        private bool _disposed;
        private bool _isOpen;

        public InMemoryDataConnection(string connectionString)
        {
            ConnectionString = connectionString;
        }

        public bool IsOpen => _isOpen;

        public string ConnectionString { get; set; } = string.Empty;

        public int OpenCallCount { get; private set; }
        public int CloseCallCount { get; private set; }
        public bool ThrowOnOpen { get; set; }
        public bool ThrowOnClose { get; set; }

        public Task OpenAsync(CancellationToken ct = default)
        {
            OpenCallCount++;
            if (ThrowOnOpen)
            {
                throw new InvalidOperationException("Mock open failed");
            }
            _isOpen = true;
            return Task.CompletedTask;
        }

        public void Close()
        {
            CloseCallCount++;
            if (ThrowOnClose)
            {
                throw new InvalidOperationException("Mock close failed");
            }
            _isOpen = false;
        }

        public IDbCommand CreateCommand(string commandText)
        {
            return new InMemoryDbCommand(commandText, this);
        }

        public ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_isOpen)
                {
                    Close();
                }
            }
            return ValueTask.CompletedTask;
        }
    }

    internal sealed class InMemoryDbCommand : IDbCommand
    {
        private bool _disposed;

        public InMemoryDbCommand(string commandText, InMemoryDataConnection connection)
        {
            CommandText = commandText;
            Connection = connection;
        }

        public string CommandText { get; }

        public IDataConnection Connection { get; }

        public int ExecuteNonQueryCallCount { get; private set; }
        public int ExecuteScalarCallCount { get; private set; }
        public bool ThrowOnExecute { get; set; }
        public int MockRowsAffected { get; set; } = 1;
        public object? MockScalarResult { get; set; }

        public void AddParameter(string name, object value)
        {
        }

        public Task<int> ExecuteNonQueryAsync(CancellationToken ct = default)
        {
            ExecuteNonQueryCallCount++;
            if (ThrowOnExecute)
            {
                throw new InvalidOperationException("Mock execute failed");
            }
            return Task.FromResult(MockRowsAffected);
        }

        public Task<object?> ExecuteScalarAsync(CancellationToken ct = default)
        {
            ExecuteScalarCallCount++;
            if (ThrowOnExecute)
            {
                throw new InvalidOperationException("Mock execute failed");
            }
            return Task.FromResult(MockScalarResult);
        }

        public ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
            }
            return ValueTask.CompletedTask;
        }
    }
}
