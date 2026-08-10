using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Contracts.Data;
using FastApi_NetCore.Core.Extensions;
using FastApi_NetCore.Core.Handlers;
using System.Net;
using System.Threading.Tasks;

namespace FastApi_NetCore.Handlers.Demo.Business
{
    internal class ProductsDbHandlers
    {
        private readonly BaseApiHandler _baseApiHandler;

        public ProductsDbHandlers(BaseApiHandler baseApiHandler)
        {
            _baseApiHandler = baseApiHandler;
        }

        [RouteConfiguration("/api/db/products/count", HttpMethodType.GET)]
        internal async Task GetProductCount(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var pool = context.GetService<IDbConnectionPool>();
                var response = context.GetService<IHttpResponseHandler>();

                var count = await pool.ExecuteAsync<int>(async conn =>
                {
                    var cmd = conn.Connection.CreateCommand("SELECT COUNT(*) FROM Products");
                    var result = await cmd.ExecuteScalarAsync();
                    return (int)(result ?? 0);
                });

                await response.SendAsync(context, new { Count = count, Source = "Products" }, true);
            }, "GetProductCount");
        }

        [RouteConfiguration("/api/db/pool/stats", HttpMethodType.GET)]
        internal async Task GetPoolStats(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var pool = context.GetService<IDbConnectionPool>();
                var response = context.GetService<IHttpResponseHandler>();
                var stats = pool.GetStatistics();
                await response.SendAsync(context, stats, true);
            }, "GetPoolStats");
        }
    }
}
