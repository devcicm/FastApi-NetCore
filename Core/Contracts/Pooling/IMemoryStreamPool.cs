namespace FastApi_NetCore.Core.Contracts.Pooling
{
    public interface IPooledMemoryStream : IDisposable
    {
        Memory<byte> Buffer { get; }
        int Length { get; }
        int Position { get; set; }
        Stream AsStream();
        void Reset();
    }

    public interface IMemoryStreamPool
    {
        IPooledMemoryStream Acquire();
        void Release(IPooledMemoryStream stream);
        MemoryStreamPoolStatistics GetStatistics();
    }

    public readonly struct MemoryStreamPoolStatistics
    {
        public int TotalPooled { get; init; }
        public int Available { get; init; }
        public int InUse { get; init; }
        public long TotalAcquisitions { get; init; }
        public long TotalReleases { get; init; }
    }
}
