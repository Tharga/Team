using Microsoft.Extensions.Logging;

namespace Tharga.Team.Service.Audit;

/// <summary>
/// Audit logger that writes to ILogger with structured logging. An entry is always one line: a line break or other control
/// character in a value is written as an escape, such as <c>\n</c>.
/// Query is not supported — returns empty results.
/// </summary>
public class LoggerAuditLogger : IAuditLogger
{
    private readonly ILogger<LoggerAuditLogger> _logger;

    public LoggerAuditLogger(ILogger<LoggerAuditLogger> logger)
    {
        _logger = logger;
    }

    public void Log(AuditEntry entry)
    {
        var level = entry.Success ? LogLevel.Information : LogLevel.Warning;

        _logger.Log(level,
            "Audit: {EventType} {Feature}:{Action} by {CallerType}:{CallerIdentity} " +
            "team:{TeamKey} scope:{ScopeChecked} result:{ScopeResult} " +
            "duration:{DurationMs}ms success:{Success} correlationId:{CorrelationId} metadata:{Metadata}",
            entry.EventType, LogText.OnOneLine(entry.Feature), LogText.OnOneLine(entry.Action),
            entry.CallerType, LogText.OnOneLine(entry.CallerIdentity),
            LogText.OnOneLine(entry.TeamKey), LogText.OnOneLine(entry.ScopeChecked), entry.ScopeResult,
            entry.DurationMs, entry.Success, entry.CorrelationId, LogText.OnOneLine(FormatMetadata(entry.Metadata)));
    }

    private static string FormatMetadata(IReadOnlyDictionary<string, string> metadata)
    {
        if (metadata is not { Count: > 0 }) return "-";
        return string.Join(", ", metadata.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}={x.Value}"));
    }

    public Task<AuditQueryResult> QueryAsync(AuditQuery query)
    {
        return Task.FromResult(new AuditQueryResult());
    }
}
