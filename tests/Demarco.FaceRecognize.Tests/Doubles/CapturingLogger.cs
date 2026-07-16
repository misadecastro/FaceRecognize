using Microsoft.Extensions.Logging;

namespace Demarco.FaceRecognize.Tests.Doubles;

/// <summary>
/// Captures everything written to it, including the rendered message and every structured state value,
/// so a test can assert on what did <em>not</em> get logged.
/// </summary>
public sealed class CapturingLogger<T> : ILogger<T>
{
    public List<CapturedEntry> Entries { get; } = [];

    public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var values = state is IReadOnlyList<KeyValuePair<string, object?>> pairs
            ? pairs.Select(p => $"{p.Key}={p.Value}").ToList()
            : [];

        Entries.Add(new CapturedEntry(logLevel, formatter(state, exception), values, exception));
    }

    /// <summary>Everything this logger saw, flattened — message, structured values, and exception text.</summary>
    public string AllText =>
        string.Join(
            Environment.NewLine,
            Entries.Select(e => $"{e.Level} {e.Message} {string.Join(" ", e.StateValues)} {e.Exception}"));

    public sealed record CapturedEntry(
        LogLevel Level,
        string Message,
        IReadOnlyList<string> StateValues,
        Exception? Exception);

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();

        public void Dispose()
        {
        }
    }
}
