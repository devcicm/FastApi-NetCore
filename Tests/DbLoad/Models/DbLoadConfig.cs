namespace FastApi_NetCore.Tests.DbLoad.Models
{
    public sealed class DbLoadConfig
    {
        public string ConnectionString { get; set; } = "Server=localhost;Database=DbLoadTest;User Id=sa;Password=Password123;TrustServerCertificate=True;";
        public int PoolSize { get; set; } = 50;
        public int ConcurrentClients { get; set; } = 100;
        public int Iterations { get; set; } = 500;
        public bool RunSchemaSetup { get; set; } = false;
        public string? CustomQuery { get; set; }
    }
}
