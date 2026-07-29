using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.IO;
using FastApi_NetCore.Core.Contracts.Pooling;

namespace FastApi_NetCore.Core.Utils.Pooling
{
    public sealed class MemoryStreamPool : IMemoryStreamPool, IDisposable
    {
        private static readonly Lazy<MemoryStreamPool> _shared = new(() => new MemoryStreamPool());
        public static MemoryStreamPool Shared => _shared.Value;

        private readonly ObjectPool<MemoryStream> _pool;
        private long _totalAcquisitions;
        private long _totalReleases;

        private MemoryStreamPool(int maxSize = 20)
        {
            _pool = new ObjectPool<MemoryStream>(
                objectFactory: () => new MemoryStream(),
                resetAction: ms =>
                {
                    ms.Position = 0;
                    ms.SetLength(0);
                },
                destroyAction: ms => ms?.Dispose(),
                maxSize: maxSize);
        }

        public IPooledMemoryStream Acquire()
        {
            Interlocked.Increment(ref _totalAcquisitions);
            var wrapper = _pool.Get();
            return new PooledMemoryStreamWrapper(wrapper);
        }

        public void Release(IPooledMemoryStream stream)
        {
            if (stream is PooledMemoryStreamWrapper wrapper)
            {
                Interlocked.Increment(ref _totalReleases);
                wrapper.Dispose();
            }
        }

        public MemoryStreamPoolStatistics GetStatistics()
        {
            return new MemoryStreamPoolStatistics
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

        private sealed class PooledMemoryStreamWrapper : IPooledMemoryStream
        {
            private readonly PooledObjectWrapper<MemoryStream> _wrapper;

            public PooledMemoryStreamWrapper(PooledObjectWrapper<MemoryStream> wrapper)
            {
                _wrapper = wrapper;
            }

            public Memory<byte> Buffer => _wrapper.Object.GetBuffer();
            public int Length => (int)_wrapper.Object.Length;
            public int Position
            {
                get => (int)_wrapper.Object.Position;
                set => _wrapper.Object.Position = value;
            }

            public Stream AsStream() => _wrapper.Object;

            public void Reset()
            {
                _wrapper.Object.Position = 0;
                _wrapper.Object.SetLength(0);
            }

            public void Dispose() => _wrapper.Dispose();
        }

        internal sealed class ObjectPool<T> : IDisposable where T : class
        {
            private readonly ConcurrentQueue<PooledObject<T>> _objects = new();
            private readonly Func<T> _objectFactory;
            private readonly Action<T> _resetAction;
            private readonly Action<T> _destroyAction;
            private readonly int _maxSize;
            private int _currentCount;
            private volatile bool _disposed;

            public ObjectPool(
                Func<T> objectFactory,
                Action<T> resetAction = null,
                Action<T> destroyAction = null,
                int maxSize = 100)
            {
                _objectFactory = objectFactory ?? throw new ArgumentNullException(nameof(objectFactory));
                _resetAction = resetAction;
                _destroyAction = destroyAction;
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
                    _destroyAction?.Invoke(obj);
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
