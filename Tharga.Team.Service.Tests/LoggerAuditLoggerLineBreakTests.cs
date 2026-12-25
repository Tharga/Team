using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// One audit entry is one line in a text log, whatever a caller has typed: a team name with a line break in it could
/// otherwise add a line that looks like an entry of its own.
/// </summary>
public class LoggerAuditLoggerLineBreakTests
{
    private const string Forged = "Audit: ServiceCall team:delete by User:somebody.else";

    private sealed class CapturingLogger : ILogger<LoggerAuditLogger>
    {
        public readonly List<string> Messages = [];
        public readonly List<IReadOnlyList<KeyValuePair<string, object>>> Values = [];
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            Values.Add((IReadOnlyList<KeyValuePair<string, object>>)state);
        }
    }

    private static readonly AuditEntry _entry = new() { Timestamp = DateTime.UtcNow, EventType = AuditEventType.ServiceCall };

    private static readonly Dictionary<string, Func<string, AuditEntry>> _fields = new()
    {
        ["Feature"] = x => _entry with { Feature = x },
        ["Action"] = x => _entry with { Action = x },
        ["CallerIdentity"] = x => _entry with { CallerIdentity = x },
        ["TeamKey"] = x => _entry with { TeamKey = x },
        ["ScopeChecked"] = x => _entry with { ScopeChecked = x },
        ["Metadata value"] = x => _entry with { Metadata = new Dictionary<string, string> { ["team.name"] = x } },
        ["Metadata key"] = x => _entry with { Metadata = new Dictionary<string, string> { [x] = "value" } }
    };

    private static readonly Dictionary<string, string> _breaks = new()
    {
        ["\n"] = @"\n",
        ["\r"] = @"\r",
        ["\r\n"] = @"\r\n",
        ["\t"] = @"\t",
        ["\v"] = @"\u000B",
        ["\f"] = @"\u000C",
        ["\0"] = @"\u0000",
        ["\u001B"] = @"\u001B",
        ["\u0085"] = @"\u0085",
        ["\u2028"] = @"\u2028",
        ["\u2029"] = @"\u2029"
    };

    public static TheoryData<string, string, string> EveryFieldAndBreak()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var field in _fields.Keys)
        foreach (var (character, shown) in _breaks)
            data.Add(field, character, shown);
        return data;
    }

    private static (string Message, IReadOnlyList<KeyValuePair<string, object>> Values) Written(AuditEntry entry)
    {
        var logger = new CapturingLogger();
        new LoggerAuditLogger(logger).Log(entry);
        return (Assert.Single(logger.Messages), Assert.Single(logger.Values));
    }

    [Theory]
    [MemberData(nameof(EveryFieldAndBreak))]
    public void ABreakInAnyField_IsShown_AndStartsNoLine(string field, string character, string shown)
    {
        var (message, values) = Written(_fields[field]($"Acme{character}{Forged}"));

        Assert.Contains($"Acme{shown}{Forged}", message, StringComparison.Ordinal);
        Assert.DoesNotContain(character, message, StringComparison.Ordinal);
        Assert.DoesNotContain(values, x => x.Key != "{OriginalFormat}" && x.Value is string text && text.Contains(character, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Åsa Öberg & Co, 東京 🙂")]
    [InlineData(@"DOMAIN\name")]
    [InlineData("two  spaces, \"quotes\" and {braces}")]
    public void OrdinaryText_IsWrittenAsItIs(string text)
    {
        foreach (var field in _fields.Values) Assert.Contains(text, Written(field(text)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyEntry_IsStillWritten()
    {
        Assert.Contains("metadata:-", Written(_entry).Message);
    }

    [Fact]
    public async Task ATeamRenamedToSomethingWithALineBreak_IsOneLineInTheLog()
    {
        var logger = new CapturingLogger();
        var composite = new CompositeAuditLogger([new LoggerAuditLogger(logger)], Options.Create(new AuditOptions()));
        var sut = new AuditingTeamServiceDecorator(Substitute.For<ITeamService>(), composite, new HttpContextAccessor());

        await sut.RenameTeamAsync<ITeamMember>("team-1", $"Acme\r\n{Forged}");

        var message = Assert.Single(logger.Messages);
        Assert.Contains($@"Acme\r\n{Forged}", message, StringComparison.Ordinal);
        Assert.Single(message.Split('\r', '\n'));
    }
}
