namespace Tharga.Team.Email;

/// <summary>What a test of a mail server's settings found.</summary>
public sealed record MailConnectionResult
{
    /// <summary>What came of it.</summary>
    public required MailConnectionKind Kind { get; init; }

    /// <summary>Why it did not work, as the server or the connection put it, for a log or a detail beside the translated <see cref="Kind"/>; null when it worked.</summary>
    public string Error { get; init; }

    /// <summary>How many mails the folder holds; null when it was not opened, and for a test of sending.</summary>
    public int? MailCount { get; init; }

    /// <summary>The folders the mailbox has, also when the one asked for is not among them; empty before sign-in and for a test of sending.</summary>
    public string[] Folders { get; init; } = [];

    /// <summary>Whether it worked.</summary>
    public bool Success => Kind == MailConnectionKind.Ok;
}
