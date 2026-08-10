using FastApi_NetCore.Tests.Integration.Fixtures;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace FastApi_NetCore.Tests.Integration.Endpoints
{
    public class ProductsDbEndpointTests : IClassFixture<HostFixture>
    {
        private readonly HostFixture _fixture;
        public ProductsDbEndpointTests(HostFixture fixture) => _fixture = fixture;

        [Fact]
        public async Task GetProductCount_ReturnsCountFromDatabase()
        {
            var response = await _fixture.Client.GetAsync("/api/db/products/count");
            response.EnsureSuccessStatusCode();
            var body = await ReadJsonAsync(response);
            Assert.True(body.GetProperty("Count").GetInt32() >= 0);
            Assert.Equal("Products", body.GetProperty("Source").GetString());
        }

        [Fact]
        public async Task GetPoolStats_ReturnsStatsWithAcquisitions()
        {
            for (int i = 0; i < 10; i++)
                await _fixture.Client.GetAsync("/api/db/products/count");

            var statsResponse = await _fixture.Client.GetAsync("/api/db/pool/stats");
            statsResponse.EnsureSuccessStatusCode();
            var stats = await ReadJsonAsync(statsResponse);
            Assert.True(stats.GetProperty("TotalAcquisitions").GetInt64() >= 10);
            Assert.True(stats.GetProperty("TotalCommandExecutions").GetInt64() >= 10);
        }

        [Fact]
        public async Task ConcurrentRequests_ExercisePool()
        {
            var tasks = Enumerable.Range(0, 50)
                .Select(_ => _fixture.Client.GetAsync("/api/db/products/count"))
                .ToArray();
            var responses = await Task.WhenAll(tasks);
            Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode));

            var statsResponse = await _fixture.Client.GetAsync("/api/db/pool/stats");
            statsResponse.EnsureSuccessStatusCode();
            var stats = await ReadJsonAsync(statsResponse);
            Assert.True(stats.GetProperty("TotalAcquisitions").GetInt64() >= 50);
        }

        private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
        {
            var content = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<JsonElement>(content);
        }
    }
}
