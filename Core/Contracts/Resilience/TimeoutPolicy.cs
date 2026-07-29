using FastApi_NetCore.Core.Interfaces.Resilience;
using System.Diagnostics;

namespace FastApi_NetCore.Core.Contracts.Resilience
{
    public class TimeoutPolicy : ITimeoutPolicy
    {
        public string Name { get; }
        public TimeSpan DefaultTimeout { get; }

        public TimeoutPolicy(string name, TimeSpan? defaultTimeout = null)
        {
            Name = name;
            DefaultTimeout = defaultTimeout ?? TimeSpan.FromSeconds(30);
        }

        public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            var effectiveTimeout = timeout ?? DefaultTimeout;
            using var timeoutCts = new CancellationTokenSource(effectiveTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                return await action().WaitAsync(effectiveTimeout, linkedCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException($"Operation timed out after {effectiveTimeout}");
            }
        }

        public async Task ExecuteAsync(Func<Task> action, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            await ExecuteAsync(async () => { await action().ConfigureAwait(false); return true; }, timeout, cancellationToken).ConfigureAwait(false);
        }
    }
}
