using Microsoft.Extensions.Logging;

namespace MiniMarket.Desktop;

internal sealed class DesktopErrorLog(string directory) : ILoggerProvider
{
    private readonly object gate = new();
    public string FilePath => Path.Combine(directory, $"errors-{DateTime.Now:yyyy-MM-dd}.log");

    public void Write(string message)
    {
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(FilePath, $"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public ILogger CreateLogger(string categoryName) => new ErrorLogger(this, categoryName);
    public void Dispose() { }

    private sealed class ErrorLogger(DesktopErrorLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level is >= LogLevel.Error and < LogLevel.None;

        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(level)) log.Write($"{category}: {formatter(state, exception)}{Environment.NewLine}{exception}");
        }
    }
}
