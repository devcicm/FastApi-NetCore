using FastApi_NetCore.Core.Interfaces.Pooling;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Contracts.Pooling
{
    public class ObjectPool<T> : IObjectPool<T>, IDisposable where T : class
    {
        private readonly ConcurrentQueue<PooledObject<T>> _objects = new();
        private readonly Func<T> _factory;
        private readonly Action<T>? _resetAction;
        private readonly int _maxSize;
        private int _totalCount;
        private long _totalHits;
        private long _totalMisses;

        public ObjectPool(Func<T> factory, Action<T>? resetAction = null, int maxSize = 100)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _resetAction = resetAction;
            _maxSize = maxSize;
        }

        public IPooledObject<T> Get()
        {
            if (_objects.TryDequeue(out var pooledObject))
            {
                Interlocked.Increment(ref _totalHits);
                pooledObject.LastUsedAt = DateTime.UtcNow;
                pooledObject.UseCount++;
                return new PooledObjectWrapper<T>(pooledObject, this);
            }

            Interlocked.Increment(ref _totalMisses);
            var newObject = _factory();
            var newPooledObject = new PooledObject<T>(newObject);
            Interlocked.Increment(ref _totalCount);
            return new PooledObjectWrapper<T>(newPooledObject, this);
        }

        public void Return(T obj)
        {
            if (obj == null) return;

            _resetAction?.Invoke(obj);

            var currentCount = Volatile.Read(ref _totalCount);
            if (currentCount >= _maxSize)
            {
                if (obj is IDisposable disposable)
                    disposable.Dispose();
                return;
            }

            var pooledObject = new PooledObject<T>(obj);
            _objects.Enqueue(pooledObject);
        }

        public PoolStatistics GetStatistics()
        {
            var available = _objects.Count;
            var inUse = Volatile.Read(ref _totalCount) - available;
            var total = Interlocked.Read(ref _totalHits) + Interlocked.Read(ref _totalMisses);

            return new PoolStatistics
            {
                TotalObjects = Volatile.Read(ref _totalCount),
                AvailableObjects = available,
                InUseObjects = inUse,
                TotalHits = Interlocked.Read(ref _totalHits),
                TotalMisses = Interlocked.Read(ref _totalMisses),
                HitRate = total == 0 ? 0 : (double)Interlocked.Read(ref _totalHits) / total
            };
        }

        internal void ReturnToPool(PooledObject<T> pooledObject)
        {
            var currentCount = Volatile.Read(ref _totalCount);
            if (currentCount >= _maxSize)
            {
                if (pooledObject.Object is IDisposable disposable)
                    disposable.Dispose();
                return;
            }

            pooledObject.LastReturnedAt = DateTime.UtcNow;
            _objects.Enqueue(pooledObject);
        }

        public void Dispose()
        {
            while (_objects.TryDequeue(out var pooledObject))
            {
                if (pooledObject.Object is IDisposable disposable)
                    disposable.Dispose();
            }
        }
    }

    public class PooledObject<T> where T : class
    {
        public T Object { get; }
        public DateTime CreatedAt { get; }
        public DateTime LastUsedAt { get; set; }
        public DateTime LastReturnedAt { get; set; }
        public int UseCount { get; set; }

        public PooledObject(T obj)
        {
            Object = obj;
            CreatedAt = DateTime.UtcNow;
            LastUsedAt = CreatedAt;
            LastReturnedAt = CreatedAt;
            UseCount = 0;
        }
    }

    public class PooledObjectWrapper<T> : IPooledObject<T> where T : class
    {
        private readonly PooledObject<T> _pooledObject;
        private readonly ObjectPool<T> _pool;
        private bool _disposed;

        public PooledObjectWrapper(PooledObject<T> pooledObject, ObjectPool<T> pool)
        {
            _pooledObject = pooledObject;
            _pool = pool;
        }

        public T Object => _pooledObject.Object;
        public bool IsValid => !_disposed && _pooledObject.Object != null;
        public PooledObjectMetadata Metadata => new()
        {
            CreatedAt = _pooledObject.CreatedAt,
            LastUsedAt = _pooledObject.LastUsedAt,
            UseCount = _pooledObject.UseCount
        };

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _pool.ReturnToPool(_pooledObject);
        }
    }
}
