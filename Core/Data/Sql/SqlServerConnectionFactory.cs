using FastApi_NetCore.Core.Contracts.Data;
using Microsoft.Data.SqlClient;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Data.Sql
{
    public sealed class SqlServerConnectionFactory : IDbConnectionFactory
    {
        private readonly string _defaultConnectionString;

        public SqlServerConnectionFactory(string connectionString)
        {
            _defaultConnectionString = connectionString;
        }

        public IDataConnection CreateConnection() => new SqlServerConnection(_defaultConnectionString);

        public IDataConnection CreateConnection(string connectionString)
            => new SqlServerConnection(connectionString);
    }

    internal sealed class SqlServerConnection : IDataConnection
    {
        private readonly SqlConnection _connection;
        private bool _disposed;

        public SqlServerConnection(string connectionString)
        {
            _connection = new SqlConnection(connectionString);
        }

        public bool IsOpen => _connection.State == System.Data.ConnectionState.Open;

        public string ConnectionString
        {
            get => _connection.ConnectionString;
            set => _connection.ConnectionString = value;
        }

        public Task OpenAsync(CancellationToken ct = default) => _connection.OpenAsync(ct);

        public void Close() => _connection.Close();

        public IDbCommand CreateCommand(string commandText)
            => new SqlServerCommand(commandText, this);

        public ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                _connection.Dispose();
            }
            return ValueTask.CompletedTask;
        }

        internal SqlConnection GetSqlConnection() => _connection;
    }

    internal sealed class SqlServerCommand : IDbCommand
    {
        private readonly SqlCommand _command;
        private readonly SqlServerConnection _connection;
        private bool _disposed;

        public SqlServerCommand(string commandText, SqlServerConnection connection)
        {
            _command = new SqlCommand(commandText);
            _connection = connection;
            _command.Connection = connection.GetSqlConnection();
        }

        public string CommandText => _command.CommandText;

        public IDataConnection Connection => _connection;

        public void AddParameter(string name, object value)
        {
            _command.Parameters.AddWithValue(name, value);
        }

        public Task<int> ExecuteNonQueryAsync(CancellationToken ct = default)
            => _command.ExecuteNonQueryAsync(ct);

        public Task<object?> ExecuteScalarAsync(CancellationToken ct = default)
            => _command.ExecuteScalarAsync(ct);

        public async ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                await _command.DisposeAsync();
            }
        }
    }
}
