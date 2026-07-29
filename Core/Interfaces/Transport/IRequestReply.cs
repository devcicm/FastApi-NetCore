namespace FastApi_NetCore.Core.Interfaces.Transport
{
    public interface IRequestReply<TRequest, TResponse>
    {
        Task<IRequestReplyResult<TResponse>> SendAsync(TRequest request, CancellationToken cancellationToken = default);
    }

    public interface IRequestReplyResult<out T>
    {
        bool IsSuccess { get; }
        T? Response { get; }
        string? ErrorMessage { get; }
        TimeSpan Elapsed { get; }
    }
}
