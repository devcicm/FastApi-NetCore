using FastApi_NetCore.Core.Contracts.Data;
using System;

namespace FastApi_NetCore.Tests.Unit.Pooling
{
    internal sealed class InMemoryDbConnectionFactory : IDbConnectionFactory
    {
        public int CreatedCount { get; private set; }
        public bool ThrowOnCreate { get; set; }
        public string LastConnectionString { get; private set; } = string.Empty;

        public IDataConnection CreateConnection()
        {
            return CreateConnection("default");
        }

        public IDataConnection CreateConnection(string connectionString)
        {
            CreatedCount++;
            LastConnectionString = connectionString;
            if (ThrowOnCreate)
            {
                throw new InvalidOperationException("Mock create failed");
            }
            return new InMemoryDataConnection(connectionString);
        }
    }
}
