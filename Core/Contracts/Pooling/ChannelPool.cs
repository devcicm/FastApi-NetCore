using FastApi_NetCore.Core.Interfaces.Pooling;
using System.Threading.Channels;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Contracts.Pooling
{
    public class ChannelPool<T> : IChannelPool<T>, IDisposable
    {
        private readonly Channel<T> _channel;
        private readonly ChannelWriter<T> _writer;
        private readonly int _capacity;
        private long _totalAcquisitions;
        private long _totalReleases;
        private long _totalTimeouts;

        public ChannelPool(int capacity = 10)
        {
            _capacity = capacity;
            _channel = Channel.CreateBounded<T>(new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });
            _writer = _channel.Writer;
        }

        public async ValueTask<IChannelLease<T>> AcquireAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _totalAcquisitions);

            var timeout = TimeSpan.FromSeconds(30);
            using var timeoutCts = new CancellationTokenSource(timeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                var item = await _channel.Reader.ReadAsync(linkedCts.Token).ConfigureAwait(false);
                return new ChannelLease<T>(item, this);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref _totalTimeouts);
                throw new TimeoutException($"Failed to acquire channel within {timeout}");
            }
        }

        public void Release(T item)
        {
            Interlocked.Increment(ref _totalReleases);
            _writer.TryWrite(item);
        }

        public ChannelPoolStatistics GetStatistics()
            => new()
            {
                TotalChannels = _capacity,
                AvailableChannels = _capacity,
                InUseChannels = 0,
                TotalAcquisitions = Interlocked.Read(ref _totalAcquisitions),
                TotalReleases = Interlocked.Read(ref _totalReleases),
                TotalTimeouts = Interlocked.Read(ref _totalTimeouts)
            };

        public void Dispose()
        {
            _writer.Complete();
        }
    }

    public class ChannelLease<T> : IChannelLease<T>
    {
        private readonly ChannelPool<T> _pool;
        private bool _disposed;

        public ChannelLease(T channel, ChannelPool<T> pool)
        {
            Channel = channel;
            _pool = pool;
        }

        public T Channel { get; }
        public bool IsValid => !_disposed;

        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;
            _pool.Release(Channel);
            await ValueTask.CompletedTask;
        }
    }
}
