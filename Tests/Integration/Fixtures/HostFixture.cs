using FastApi_NetCore.Core.Contracts.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace FastApi_NetCore.Tests.Integration.Fixtures
{
    public sealed class HostFixture : IAsyncLifetime
    {
        private IHost? _host;
        public HttpClient Client { get; private set; } = null!;
        public string BaseUrl { get; private set; } = null!;
        public IDbConnectionPool? Pool => _host?.Services.GetService<IDbConnectionPool>();
        private readonly string _connStr;

        public HostFixture()
        {
            _connStr = Environment.GetEnvironmentVariable("TEST_CONNSTR")
                ?? "Server=localhost;Database=DbLoadTest;User Id=test_app;Password=TestPass123!;TrustServerCertificate=True;";
        }

        public async Task InitializeAsync()
        {
            Environment.SetEnvironmentVariable("FASTAPI_TEST_ENVIRONMENT", "true");

            var port = GetFreePort();
            BaseUrl = $"http://127.0.0.1:{port}/";
            Console.WriteLine($"[Fixture] Starting host on {BaseUrl}");

            try
            {
                _host = Program.BuildHost(
                    Array.Empty<string>(),
                    httpPrefix: BaseUrl,
                    connStr: _connStr,
                    useWindowsService: false);

                await _host.StartAsync();
                Client = new HttpClient { BaseAddress = new Uri(BaseUrl), Timeout = TimeSpan.FromSeconds(10) };
                Client.DefaultRequestHeaders.Add("User-Agent", "FastApi-TestClient/1.0");

                if (!await WaitForServerReady())
                    throw new InvalidOperationException("Server failed to start");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Fixture] ERROR: {ex}");
                throw;
            }
        }

        public async Task DisposeAsync()
        {
            Client?.Dispose();
            if (_host != null)
            {
                await _host.StopAsync();
                _host.Dispose();
            }
        }

        private static int GetFreePort()
        {
            var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private async Task<bool> WaitForServerReady()
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    var response = await Client.GetAsync("/dev/ping");
                    if (response.IsSuccessStatusCode) return true;
                }
                catch { }
                await Task.Delay(200);
            }

            foreach (var path in new[] { "/dev/ping", "/hello", "/api/db/products/count" })
            {
                try
                {
                    var r = await Client.GetAsync(path);
                    var body = await r.Content.ReadAsStringAsync();
                    Console.WriteLine($"[Fixture] {path} -> {r.StatusCode}: {body.Substring(0, Math.Min(80, body.Length))}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Fixture] {path} -> ERROR: {ex.Message}");
                }
            }
            return false;
        }
    }
}
