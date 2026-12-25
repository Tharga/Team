using System.Globalization;
using System.Text.RegularExpressions;

namespace Tharga.Team.Email.Tests;

/// <summary>A mail in a <see cref="FakeMailServer"/>'s mailbox, and what the server answers when it is searched for and fetched.</summary>
internal sealed partial record FakeMail(uint Uid, DateTimeOffset Received, string Content = null)
{
    private const string DateFormat = "dd-MMM-yyyy";

    /// <summary>The size the server says it has; null for the size it has.</summary>
    public long? StatedSize { get; init; }

    /// <summary>Whether it is deleted between the search and the read.</summary>
    public bool IsGone { get; init; }

    private string Raw => Content ?? $"Message-ID: <m{Uid}@example.org>\r\nFrom: anna@example.org\r\nTo: registry@example.org\r\nSubject: Mail {Uid}\r\n\r\nHej\r\n";

    public static IEnumerable<string> Searched(IEnumerable<FakeMail> mails, string argument)
    {
        var from = uint.Parse(UidFrom().Match(argument).Groups[1].Value, CultureInfo.InvariantCulture);
        var since = Since().Match(argument) is { Success: true } x ? DateTime.ParseExact(x.Groups[1].Value, "d-MMM-yyyy", CultureInfo.InvariantCulture) : DateTime.MinValue;

        return [$"* SEARCH {string.Join(' ', mails.Where(m => m.Uid >= from && m.Received.Date >= since).Select(m => m.Uid))}".TrimEnd()];
    }

    public static IEnumerable<string> Fetched(IEnumerable<FakeMail> mails, string argument)
    {
        var wanted = argument.Split(' ')[1].Split(',').Select(x => x.Split(':')).Select(x => (From: uint.Parse(x[0]), To: uint.Parse(x[^1]))).ToArray();
        var found = mails.Where(m => wanted.Any(w => m.Uid >= w.From && m.Uid <= w.To));

        return argument.Contains("BODY", StringComparison.Ordinal)
            ? found.Where(m => !m.IsGone).Select(m => $"* {m.Uid} FETCH (UID {m.Uid} BODY[] {{{m.Raw.Length}}}\r\n{m.Raw})")
            : found.Select(m => $"* {m.Uid} FETCH (UID {m.Uid} INTERNALDATE \"{m.Received.ToString($"{DateFormat} HH:mm:ss", CultureInfo.InvariantCulture)} {m.Received.ToString("zzz", CultureInfo.InvariantCulture).Replace(":", string.Empty)}\" RFC822.SIZE {m.StatedSize ?? m.Raw.Length})");
    }

    [GeneratedRegex(@"UID (\d+):")]
    private static partial Regex UidFrom();

    [GeneratedRegex(@"SINCE ""?(\d+-\w+-\d+)")]
    private static partial Regex Since();
}
