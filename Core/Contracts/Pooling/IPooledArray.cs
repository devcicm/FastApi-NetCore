namespace FastApi_NetCore.Core.Contracts.Pooling
{
    public interface IPooledArray<T> : IDisposable
    {
        T[] Array { get; }
        int Length { get; }
        Span<T> AsSpan();
        ReadOnlySpan<T> AsReadOnlySpan();
        Memory<T> AsMemory();
        ReadOnlyMemory<T> AsReadOnlyMemory();
    }

    public interface IPooledArrayFactory
    {
        IPooledArray<T> Rent<T>(int minimumLength) where T : unmanaged;
        IPooledArray<byte> RentByteArray(int minimumLength);
    }
}
