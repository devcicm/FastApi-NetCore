using System;
using System.Collections.Concurrent;
using System.Text;

namespace FastApi_NetCore.Core.Utils.Pooling
{
    public sealed class StringBuilderPool : IDisposable
    {
        private static readonly Lazy<StringBuilderPool> _shared = new(() => new StringBuilderPool());
        public static StringBuilderPool Shared => _shared.Value;

        private readonly ObjectPool<StringBuilder> _pool;
        private long _totalAcquisitions;
        private long _totalReleases;

        private StringBuilderPool(int maxSize = 50)
        {
            _pool = new ObjectPool<StringBuilder>(
                objectFactory: () => new StringBuilder(1024),
                resetAction: sb => sb.Clear(),
                maxSize: maxSize);
        }

        public PooledStringBuilder Acquire()
        {
            Interlocked.Increment(ref _totalAcquisitions);
            var wrapper = _pool.Get();
            return new PooledStringBuilder(wrapper);
        }

        public void Release(PooledStringBuilder pooled)
        {
            Interlocked.Increment(ref _totalReleases);
            pooled.Dispose();
        }

        public StringBuilderPoolStatistics GetStatistics()
        {
            return new StringBuilderPoolStatistics
            {
                TotalPooled = _pool.CurrentCount,
                Available = _pool.QueuedCount,
                InUse = _pool.CurrentCount - _pool.QueuedCount,
                TotalAcquisitions = Interlocked.Read(ref _totalAcquisitions),
                TotalReleases = Interlocked.Read(ref _totalReleases)
            };
        }

        public void Dispose()
        {
            _pool.Dispose();
        }

        public readonly struct StringBuilderPoolStatistics
        {
            public int TotalPooled { get; init; }
            public int Available { get; init; }
            public int InUse { get; init; }
            public long TotalAcquisitions { get; init; }
            public long TotalReleases { get; init; }
        }

        public sealed class PooledStringBuilder : IDisposable
        {
            private readonly PooledObjectWrapper<StringBuilder> _wrapper;

            internal PooledStringBuilder(PooledObjectWrapper<StringBuilder> wrapper)
            {
                _wrapper = wrapper;
            }

            public StringBuilder Instance => _wrapper.Object;

            public int Length => _wrapper.Object.Length;
            public int Capacity => _wrapper.Object.Capacity;

            public void Clear() => _wrapper.Object.Clear();
            public StringBuilder Append(char value) => _wrapper.Object.Append(value);
            public StringBuilder Append(string value) => _wrapper.Object.Append(value);
            public StringBuilder AppendLine() => _wrapper.Object.AppendLine();
            public StringBuilder AppendLine(string value) => _wrapper.Object.AppendLine(value);
            public override string ToString() => _wrapper.Object.ToString();
            public string ToString(int startIndex, int length) => _wrapper.Object.ToString(startIndex, length);

            public void Dispose() => _wrapper.Dispose();
        }

        internal sealed class ObjectPool<T> : IDisposable where T : class
        {
            private readonly ConcurrentQueue<PooledObject<T>> _objects = new();
            private readonly Func<T> _objectFactory;
            private readonly Action<T> _resetAction;
            private readonly int _maxSize;
            private int _currentCount;
            private volatile bool _disposed;

            public ObjectPool(
                Func<T> objectFactory,
                Action<T> resetAction = null,
                int maxSize = 100)
            {
                _objectFactory = objectFactory ?? throw new ArgumentNullException(nameof(objectFactory));
                _resetAction = resetAction;
                _maxSize = maxSize;
            }

            public PooledObjectWrapper<T> Get()
            {
                if (_disposed) throw new ObjectDisposedException(nameof(ObjectPool<T>));

                while (_objects.TryDequeue(out var pooledObject))
                {
                    if (pooledObject.IsValid())
                    {
                        pooledObject.LastUsed = DateTime.UtcNow;
                        pooledObject.UseCount++;
                        return new PooledObjectWrapper<T>(pooledObject, this);
                    }
                    DestroyObject(pooledObject.Object);
                    Interlocked.Decrement(ref _currentCount);
                }

                var newObject = _objectFactory();
                Interlocked.Increment(ref _currentCount);
                return new PooledObjectWrapper<T>(new PooledObject<T>(newObject), this);
            }

            public int CurrentCount => _currentCount;
            public int QueuedCount => _objects.Count;

            internal void Return(PooledObject<T> pooledObject)
            {
                if (_disposed || !pooledObject.IsValid())
                {
                    DestroyObject(pooledObject.Object);
                    Interlocked.Decrement(ref _currentCount);
                    return;
                }

                _resetAction?.Invoke(pooledObject.Object);
                pooledObject.LastReturned = DateTime.UtcNow;

                if (Volatile.Read(ref _currentCount) >= _maxSize)
                {
                    DestroyObject(pooledObject.Object);
                    Interlocked.Decrement(ref _currentCount);
                    return;
                }

                _objects.Enqueue(pooledObject);
            }

            private void DestroyObject(T obj)
            {
                try
                {
                    if (obj is IDisposable disposable)
                        disposable.Dispose();
                }
                catch { }
            }

            public void Dispose()
            {
                _disposed = true;
                while (_objects.TryDequeue(out var pooledObject))
                {
                    DestroyObject(pooledObject.Object);
                }
            }
        }

        internal sealed class PooledObject<T> where T : class
        {
            public T Object { get; }
            public DateTime CreatedAt { get; }
            public DateTime LastUsed { get; set; }
            public DateTime LastReturned { get; set; }
            public int UseCount { get; set; }

            public PooledObject(T obj)
            {
                Object = obj;
                CreatedAt = DateTime.UtcNow;
                LastUsed = CreatedAt;
                LastReturned = CreatedAt;
                UseCount = 0;
            }

            public bool IsValid() => Object != null;
        }

        internal sealed class PooledObjectWrapper<T> : IDisposable where T : class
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

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _pool.Return(_pooledObject);
            }
        }
    }
}
