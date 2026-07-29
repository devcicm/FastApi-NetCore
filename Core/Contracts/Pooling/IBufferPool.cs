namespace FastApi_NetCore.Core.Contracts.Pooling
{
    public interface IBufferPool<T> where T : unmanaged
    {
        T[] Rent(int minimumLength);
        void Return(T[] array);
        BufferPoolStatistics GetStatistics();
    }

    public readonly struct BufferPoolStatistics
    {
        public long TotalRents { get; init; }
        public long TotalReturns { get; init; }
        public long Hits { get; init; }
        public long Misses { get; init; }
        public double HitRate { get; init; }
        public int LargestPooledArray { get; init; }
    }
}
