namespace FastApi_NetCore.Core.Interfaces.Pooling
{
    public interface IChannelPool<T>
    {
        ValueTask<IChannelLease<T>> AcquireAsync(CancellationToken cancellationToken = default);
        void Release(T item);
        ChannelPoolStatistics GetStatistics();
    }

    public interface IChannelLease<T> : IAsyncDisposable
    {
        T Channel { get; }
        bool IsValid { get; }
    }

    public readonly struct ChannelPoolStatistics
    {
        public int TotalChannels { get; init; }
        public int AvailableChannels { get; init; }
        public int InUseChannels { get; init; }
        public long TotalAcquisitions { get; init; }
        public long TotalReleases { get; init; }
        public long TotalTimeouts { get; init; }
    }
}
