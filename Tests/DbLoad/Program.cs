using FastApi_NetCore.Tests.DbLoad;
using FastApi_NetCore.Tests.DbLoad.Models;
using System;
using System.Threading.Tasks;

namespace FastApi_NetCore.Tests.DbLoad
{
    public static class Program
    {
        public static async Task Main(string[] args)
        {
            Console.WriteLine("================================================");
            Console.WriteLine("  FastApi NetCore - DB Connection Pool Load Test");
            Console.WriteLine("================================================");
            Console.WriteLine();

            var config = new DbLoadConfig
            {
                ConnectionString = GetConnectionString(args),
                PoolSize = GetArgInt(args, "pool-size", 50),
                ConcurrentClients = GetArgInt(args, "clients", 100),
                Iterations = GetArgInt(args, "iterations", 500),
                RunSchemaSetup = GetArgBool(args, "setup")
            };

            if (config.RunSchemaSetup)
            {
                Console.WriteLine("Running schema setup...");
                await RunSchemaSetupAsync(config.ConnectionString);
            }

            var runner = new DbLoadTestRunner(config);

            try
            {
                var result = await runner.RunAsync();

                Console.WriteLine();
                Console.WriteLine("================================================");
                Console.WriteLine("  RESULTS");
                Console.WriteLine("================================================");
                Console.WriteLine($"  Duration: {result.DurationMs}ms");
                Console.WriteLine($"  Total Operations: {result.TotalOperations:N0}");
                Console.WriteLine($"  Successful: {result.SuccessfulOperations:N0}");
                Console.WriteLine($"  Failed: {result.FailedOperations:N0}");
                Console.WriteLine($"  Mean Latency: {result.MeanLatencyMs:F2}ms");
                Console.WriteLine($"  P50 Latency: {result.P50LatencyMs:F2}ms");
                Console.WriteLine($"  P95 Latency: {result.P95LatencyMs:F2}ms");
                Console.WriteLine($"  P99 Latency: {result.P99LatencyMs:F2}ms");
                Console.WriteLine();
                Console.WriteLine("  POOL STATISTICS:");
                Console.WriteLine($"    Total Acquisitions: {result.PoolStats.TotalAcquisitions:N0}");
                Console.WriteLine($"    Total Releases: {result.PoolStats.TotalReleases:N0}");
                Console.WriteLine($"    Current Pooled: {result.PoolStats.CurrentPooledConnections:N0}");
                Console.WriteLine($"    Connection Errors: {result.PoolStats.TotalConnectionErrors:N0}");
                Console.WriteLine($"    Command Executions: {result.PoolStats.TotalCommandExecutions:N0}");
                Console.WriteLine($"    Avg Wait Time: {result.PoolStats.AverageConnectionWaitTimeMs:F2}ms");
                Console.WriteLine();

                if (result.FailedOperations == 0)
                {
                    Console.WriteLine("  [SUCCESS] All operations completed without errors!");
                }
                else
                {
                    var errorRate = (double)result.FailedOperations / result.TotalOperations * 100;
                    Console.WriteLine($"  [WARNING] Error rate: {errorRate:F2}%");
                }
            }
            finally
            {
                runner.Dispose();
            }
        }

        private static string GetConnectionString(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--connection" || args[i] == "-c")
                    return args[i + 1];
            }
            return "Server=localhost;Database=DbLoadTest;User Id=sa;Password=Password123;TrustServerCertificate=True;";
        }

        private static int GetArgInt(string[] args, string name, int defaultValue)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == $"--{name}")
                    return int.Parse(args[i + 1]);
            }
            return defaultValue;
        }

        private static bool GetArgBool(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == $"--{name}" || args[i] == $"-{name[0]}")
                    return true;
            }
            return false;
        }

        private static async Task RunSchemaSetupAsync(string connectionString)
        {
            try
            {
                using var conn = new Microsoft.Data.SqlClient.SqlConnection(connectionString);
                await conn.OpenAsync();

                var createDbCmd = new Microsoft.Data.SqlClient.SqlCommand(
                    "IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = 'DbLoadTest') CREATE DATABASE DbLoadTest", conn);
                await createDbCmd.ExecuteNonQueryAsync();

                var useDbCmd = new Microsoft.Data.SqlClient.SqlCommand("USE DbLoadTest", conn);
                await useDbCmd.ExecuteNonQueryAsync();

                var createProductsTable = new Microsoft.Data.SqlClient.SqlCommand(@"
                    IF OBJECT_ID('Products', 'U') IS NOT NULL DROP TABLE Products;
                    CREATE TABLE Products (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        Name NVARCHAR(200) NOT NULL,
                        Price DECIMAL(10,2) NOT NULL,
                        Stock INT NOT NULL DEFAULT 0,
                        CreatedAt DATETIME2(3) DEFAULT GETUTCDATE()
                    )", conn);
                await createProductsTable.ExecuteNonQueryAsync();

                var seedData = new Microsoft.Data.SqlClient.SqlCommand(@"
                    INSERT INTO Products (Name, Price, Stock) VALUES
                    ('Product Alpha', 19.99, 100),
                    ('Product Beta', 29.99, 200),
                    ('Product Gamma', 39.99, 150)", conn);
                await seedData.ExecuteNonQueryAsync();

                Console.WriteLine("  Schema setup completed successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  [ERROR] Schema setup failed: {ex.Message}");
                throw;
            }
        }
    }
}
