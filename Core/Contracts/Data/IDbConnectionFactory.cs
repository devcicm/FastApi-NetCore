namespace FastApi_NetCore.Core.Contracts.Data
{
    public interface IDbConnectionFactory
    {
        IDataConnection CreateConnection();
        IDataConnection CreateConnection(string connectionString);
    }
}
