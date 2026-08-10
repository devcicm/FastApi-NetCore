using FastApi_NetCore.Core.Interfaces;
using System;

namespace FastApi_NetCore.Tests.Unit.Helpers
{
    internal sealed class NoopLoggerService : ILoggerService
    {
        public void LogDebug(string message) { }
        public void LogInformation(string message) { }
        public void LogWarning(string message) { }
        public void LogError(string message) { }
        public void LogTrace(string message) { }
        public void LogCritical(string message) { }
        public void Dispose() { }
    }
}
