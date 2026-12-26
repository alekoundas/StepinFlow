using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests.Shared
{
    /// <summary>What one of the projects wrote into the log.</summary>
    public sealed class TestLog : ILoggerProvider, ILogger
    {
        private readonly string _project;

        public TestLog(string project)
        {
            _project = project;
        }

        /// <summary>Each entry with the words of its exception, if it has one.</summary>
        public ConcurrentQueue<string> Entries { get; } = new ConcurrentQueue<string>();

        public ILogger CreateLogger(string categoryName)
        {
            if (categoryName.StartsWith($"{_project}.", StringComparison.Ordinal))
                return this;

            return NullLogger.Instance;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Enqueue($"{logLevel}: {formatter(state, exception)} {exception?.Message}".TrimEnd());
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public void Dispose()
        {
        }
    }
}
