using FastApi_NetCore.Core.Contracts.Pooling;
using System.Buffers;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Utils.Pooling
{
    public sealed class BufferPool : IBufferPool<byte>, IDisposable
    {
        private static readonly Lazy<BufferPool> _shared = new(() => new BufferPool());
        public static BufferPool Shared => _shared.Value;

        private readonly ArrayPool<byte> _arrayPool;
        private long _totalRents;
        private long _totalReturns;
        private long _hits;
        private long _misses;
        private int _largestPooledArray;
        private readonly ConcurrentDictionary<int, int> _sizeDistribution = new();

        private BufferPool()
        {
            _arrayPool = ArrayPool<byte>.Shared;
        }

        public byte[] Rent(int minimumLength)
        {
            Interlocked.Increment(ref _totalRents);

            var array = _arrayPool.Rent(minimumLength);

            if (array.Length > _largestPooledArray)
            {
                Interlocked.Exchange(ref _largestPooledArray, array.Length);
            }

            _sizeDistribution.AddOrUpdate(array.Length, 1, (_, c) => c + 1);

            Interlocked.Increment(ref _hits);

            return array;
        }

        public void Return(byte[] array)
        {
            if (array == null) return;

            Interlocked.Increment(ref _totalReturns);
            _arrayPool.Return(array, clearArray: true);
        }

        public BufferPoolStatistics GetStatistics()
        {
            var total = Interlocked.Read(ref _totalRents);
            return new BufferPoolStatistics
            {
                TotalRents = Interlocked.Read(ref _totalRents),
                TotalReturns = Interlocked.Read(ref _totalReturns),
                Hits = Interlocked.Read(ref _hits),
                Misses = Interlocked.Read(ref _misses),
                HitRate = total > 0 ? (double)Interlocked.Read(ref _hits) / total : 0,
                LargestPooledArray = _largestPooledArray
            };
        }

        public void Dispose()
        {
        }
    }
}
