namespace FastApi_NetCore.Core.Interfaces.Pooling
{
    public interface IObjectPool<T> where T : class
    {
        IPooledObject<T> Get();
        void Return(T obj);
        PoolStatistics GetStatistics();
    }

    public interface IPooledObject<T> : IDisposable where T : class
    {
        T Object { get; }
        bool IsValid { get; }
        PooledObjectMetadata Metadata { get; }
    }

    public readonly struct PooledObjectMetadata
    {
        public DateTime CreatedAt { get; init; }
        public DateTime LastUsedAt { get; init; }
        public int UseCount { get; init; }
    }

    public readonly struct PoolStatistics
    {
        public int TotalObjects { get; init; }
        public int AvailableObjects { get; init; }
        public int InUseObjects { get; init; }
        public long TotalHits { get; init; }
        public long TotalMisses { get; init; }
        public double HitRate { get; init; }
    }
}
