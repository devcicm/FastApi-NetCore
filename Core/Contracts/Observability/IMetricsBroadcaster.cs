using System.Net;

namespace FastApi_NetCore.Core.Contracts.Observability
{
    public interface IMetricsBroadcaster
    {
        string RegisterClient(HttpListenerResponse response);
        bool UnregisterClient(string clientId);
        int ClientCount { get; }
        ValueTask BroadcastAsync(TrafficMetricsSnapshot snapshot, CancellationToken cancellationToken = default);
    }

    public interface IMetricsBroadcasterFactory
    {
        IMetricsBroadcaster Create();
    }
}
