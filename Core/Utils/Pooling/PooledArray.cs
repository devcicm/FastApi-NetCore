using FastApi_NetCore.Core.Contracts.Pooling;
using System.Buffers;

namespace FastApi_NetCore.Core.Utils.Pooling
{
    public sealed class PooledArray<T> : IPooledArray<T> where T : unmanaged
    {
        private readonly T[] _array;
        private readonly ArrayPool<T> _pool;
        private bool _disposed;

        public PooledArray(T[] array, ArrayPool<T> pool)
        {
            _array = array;
            _pool = pool;
        }

        public T[] Array => _array;
        public int Length => _array.Length;
        public Span<T> AsSpan() => _array.AsSpan();
        public ReadOnlySpan<T> AsReadOnlySpan() => _array;
        public Memory<T> AsMemory() => _array.AsMemory();
        public ReadOnlyMemory<T> AsReadOnlyMemory() => _array;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _pool.Return(_array, clearArray: true);
        }
    }

    public sealed class PooledByteArray : IPooledArray<byte>
    {
        private readonly byte[] _array;
        private bool _disposed;

        public PooledByteArray(byte[] array)
        {
            _array = array;
        }

        public byte[] Array => _array;
        public int Length => _array.Length;
        public Span<byte> AsSpan() => _array.AsSpan();
        public ReadOnlySpan<byte> AsReadOnlySpan() => _array;
        public Memory<byte> AsMemory() => _array.AsMemory();
        public ReadOnlyMemory<byte> AsReadOnlyMemory() => _array;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            BufferPool.Shared.Return(_array);
        }
    }

    public sealed class PooledArrayFactory : IPooledArrayFactory
    {
        private static readonly Lazy<PooledArrayFactory> _shared = new(() => new PooledArrayFactory());
        public static PooledArrayFactory Shared => _shared.Value;

        private static readonly ArrayPool<byte> ByteArrayPool = ArrayPool<byte>.Shared;
        private static readonly ArrayPool<char> CharArrayPool = ArrayPool<char>.Shared;

        public IPooledArray<T> Rent<T>(int minimumLength) where T : unmanaged
        {
            var pool = ArrayPool<T>.Shared;
            var array = pool.Rent(minimumLength);
            return new PooledArray<T>(array, pool);
        }

        public IPooledArray<byte> RentByteArray(int minimumLength)
        {
            var array = ByteArrayPool.Rent(minimumLength);
            return new PooledByteArray(array);
        }
    }
}
