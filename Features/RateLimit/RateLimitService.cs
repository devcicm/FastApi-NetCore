using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Utils;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace FastApi_NetCore.Features.RateLimit
{
    public class RateLimitService : IRateLimitService
    {
        private readonly RateLimitConfig _config;
        private readonly ConcurrentDictionary<string, ClientRateLimitInfo> _clientRequests = new();
        private static volatile bool _rateLimitBypassed = false;
        private static Timer? _bypassResetTimer;

        public RateLimitService(IOptions<RateLimitConfig> config)
        {
            _config = config.Value;
        }

        public bool IsBypassed => _rateLimitBypassed;

        public bool IsRequestAllowed(string clientId, string endpoint)
        {
            if (_rateLimitBypassed)
            {
                return true;
            }

            var rule = GetRateLimitRule(clientId, endpoint);
            var nowTicks = DateTime.UtcNow.Ticks;
            var cutoffTicks = nowTicks - rule.TimeWindow.Ticks;

            var clientInfo = _clientRequests.GetOrAdd(clientId, _ => new ClientRateLimitInfo());

            clientInfo.CleanOldTimestamps(cutoffTicks);

            if (clientInfo.GetCurrentCount() >= rule.RequestLimit)
            {
                return false;
            }

            clientInfo.AddTimestamp(nowTicks);
            return true;
        }

        public void EnableBypass(TimeSpan? duration = null)
        {
            _rateLimitBypassed = true;
            _bypassResetTimer?.Dispose();
            _bypassResetTimer = null;

            if (duration.HasValue)
            {
                _bypassResetTimer = new Timer(_ =>
                {
                    DisableBypass();
                }, null, duration.Value, Timeout.InfiniteTimeSpan);
            }
        }

        public void DisableBypass()
        {
            _rateLimitBypassed = false;
            _bypassResetTimer?.Dispose();
            _bypassResetTimer = null;
        }

        public int GetRetryAfter(string clientId, string endpoint)
        {
            var rule = GetRateLimitRule(clientId, endpoint);
            var nowTicks = DateTime.UtcNow.Ticks;

            if (_clientRequests.TryGetValue(clientId, out var clientInfo) &&
                clientInfo.TryGetOldestTimestamp(out var oldestTimestampTicks))
            {
                var timePassedTicks = nowTicks - oldestTimestampTicks;
                var remainingTicks = rule.TimeWindow.Ticks - timePassedTicks;
                return (int)Math.Max(0, TimeSpan.FromTicks(remainingTicks).TotalSeconds);
            }

            return (int)rule.TimeWindow.TotalSeconds;
        }

        private RateLimitRule GetRateLimitRule(string clientId, string endpoint)
        {
            if (_config.ClientSpecificRules.TryGetValue(clientId, out var clientRule))
            {
                return clientRule;
            }

            if (_config.EndpointSpecificRules.TryGetValue(endpoint, out var endpointRule))
            {
                return endpointRule;
            }

            return new RateLimitRule
            {
                RequestLimit = _config.DefaultRequestLimit,
                TimeWindow = _config.DefaultTimeWindow
            };
        }

        private class ClientRateLimitInfo
        {
            private readonly ConcurrentQueue<long> _requestTimestamps = new();
            private readonly LockFreeCounters.AtomicCounter _requestCount = new();

            public void AddTimestamp(long timestampTicks)
            {
                _requestTimestamps.Enqueue(timestampTicks);
                _requestCount.Increment();
            }

            public void CleanOldTimestamps(long cutoffTicks)
            {
                while (_requestTimestamps.TryPeek(out var timestamp) && timestamp < cutoffTicks)
                {
                    if (_requestTimestamps.TryDequeue(out _))
                    {
                        _requestCount.Decrement();
                    }
                }
            }

            public long GetCurrentCount() => _requestCount.Value;

            public bool TryGetOldestTimestamp(out long timestamp)
            {
                return _requestTimestamps.TryPeek(out timestamp);
            }
        }
    }
}