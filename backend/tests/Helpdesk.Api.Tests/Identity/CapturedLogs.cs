using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using Xunit;

namespace Helpdesk.Api.Tests.Identity;

internal sealed class CapturedLogs : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<(LogLevel Level, string Message, KeyValuePair<string, object?>[] Properties,
        Exception? Exception)> entries = new();

    public ILogger CreateLogger(string categoryName) => this;
    public bool IsEnabled(LogLevel logLevel) => true;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => entries.Enqueue((logLevel, formatter(state, exception),
            state is IEnumerable<KeyValuePair<string, object?>> properties ? properties.ToArray() : [], exception));

    public void AssertTrace(LogLevel level, string? expectedTraceId = null) =>
        Assert.True(entries.Any(entry => entry.Level == level && entry.Properties.Any(property =>
            property.Key == "TraceId" && property.Value is string traceId && !string.IsNullOrWhiteSpace(traceId)
            && (expectedTraceId is null || traceId == expectedTraceId) && entry.Message.Contains(traceId))),
            "Expected a trace ID in the structured properties and formatted message.");

    public void AssertRedacted(params string[] secrets)
    {
        bool ContainsSecret(string? text) =>
            text is not null && secrets.Any(secret => text.Contains(secret, StringComparison.OrdinalIgnoreCase));

        Assert.False(entries.Any(entry => ContainsSecret(entry.Message)), "A formatted log message contains sensitive data.");
        Assert.False(entries.Any(entry => entry.Properties.Any(property =>
            ContainsSecret(property.Key) || ContainsSecret(property.Value?.ToString()))),
            "A structured log property contains sensitive data.");
        Assert.False(entries.Any(entry => ContainsSecret(entry.Exception?.ToString())),
            "A logged exception contains sensitive data.");
    }

    public void Dispose() { }
}
