using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using MailKit.Search;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Tharga.Team.Email;

/// <summary>
/// Sends over SMTP and reads over IMAP, using MailKit.
/// </summary>
/// <remarks>
/// <b>Never throws</b>, matching <c>SlackClient</c>. A failed send comes back as a failed
/// <see cref="MailSendResult"/> and a failed read as an empty fetch at the unchanged position carrying
/// <see cref="MailFetchResult.Error"/>, so a mail
/// server being down delays a conversation instead of breaking the application that hosts it.
/// <para>
/// <b>A connection per operation.</b> Both clients are opened, used and disposed rather than pooled. A
/// long-lived IMAP connection is the shape this design rejected when it chose polling over a socket: it is
/// process-local state that has to be revived after every network blip, and it buys nothing at a poll
/// interval measured in minutes.
/// </para>
/// <para>
/// <b>Every mail read has its sender checked</b> by <see cref="DkimSenderVerifier"/>, the process-wide one over
/// DNS unless another is given, so <see cref="InboundMail.SenderVerified"/> means the same on every read path.
/// </para>
/// <para>
/// <b>With a <see cref="GuardedMailConnector"/> the server is one a team named</b>: it is connected to only over the
/// connector's socket, and nobody signs in before the connection is encrypted.
/// </para>
/// <para>
/// <b>With an <see cref="OwnedMailbox"/> a read is bounded</b> by it, and takes only mail its server received after a point in time.
/// </para>
/// </remarks>
internal sealed class MailClient(IOptions<MailOptions> options, ILogger<MailClient> logger = null, DkimSenderVerifier senderVerifier = null, MailReadHealth health = null, GuardedMailConnector connector = null, OwnedMailbox owned = null, TimeSpan? sendTimeout = null) : IMailClient
{
    private readonly MailReadHealth _health = health ?? MailReadHealth.Shared;
    /// <summary>How many messages one poll will take, so a large backlog cannot stall a deployment.</summary>
    private const int MaxMessagesPerFetch = 100;

    /// <summary>How many folders a test of the mailbox names.</summary>
    private const int MaxFoldersListed = 500;

    private readonly MailOptions _options = options?.Value ?? new MailOptions();

    public bool CanSend => _options.Smtp.IsConfigured && !string.IsNullOrWhiteSpace(_options.FromAddress);

    public bool CanRead => _options.Imap.IsConfigured;

    public string DefaultFrom => string.IsNullOrWhiteSpace(_options.FromAddress) ? null : _options.FromAddress.Trim();

    public async Task<MailSendResult> SendAsync(OutboundMail mail, CancellationToken cancellationToken = default)
    {
        if (!CanSend) return MailSendResult.Failed("Email is not configured for sending.");
        if (string.IsNullOrWhiteSpace(mail.To)) return MailSendResult.Failed("No recipient.");

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (sendTimeout is { } timeout) limit.CancelAfter(timeout);
        var isConnecting = false;

        try
        {
            var message = MailMessageFactory.Create(mail, _options);

            using var client = new SmtpClient { Timeout = (int)_options.Timeout.TotalMilliseconds };

            isConnecting = true;
            await ConnectAsync(client, _options.Smtp, limit.Token);
            isConnecting = false;

            await client.SendAsync(message, limit.Token);
            await SayGoodbyeAsync(client, limit.Token);

            return MailSendResult.Ok(message.MessageId);
        }
        catch (Exception e)
        {
            // The recipient is deliberately not logged: an address is personal data, and logs travel further than mail.
            logger?.Log(connector == null ? LogLevel.Error : LogLevel.Warning, e, "A mail could not be sent.");

            if (e is SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted }) return MailSendResult.SenderNotAccepted(e.Message);

            var isUnreachable = MailConnectionFailure.KindOf(e) == MailConnectionKind.Unreachable;

            return MailSendResult.Failed(connector != null && isUnreachable ? MailConnectionException.UnreachableMessage : e.Message) with { ServerFailed = isConnecting || isUnreachable };
        }
    }

    public Task<MailFetchResult> FetchAsync(MailFetchPosition position, CancellationToken cancellationToken = default) => FetchAsync(position, false, cancellationToken);

    /// <summary>Fetches as <see cref="FetchAsync(MailFetchPosition, CancellationToken)"/> does, and with <paramref name="includeRaw"/> keeps each message as it arrived.</summary>
    public async Task<MailFetchResult> FetchAsync(MailFetchPosition position, bool includeRaw, CancellationToken cancellationToken = default)
    {
        if (!CanRead) return MailFetchResult.Empty(position);

        var folderName = _options.Folder ?? "INBOX";
        var key = MailReadHealth.KeyOf(_options.Imap, folderName, owned?.Owner);
        var credential = MailReadHealth.CredentialOf(_options.Imap);

        using var scope = logger?.BeginScope(LoggedAs(folderName));

        if (_health.DeferredUntil(key, credential) is { } until)
        {
            logger?.LogDebug("The mailbox is not tried until {RetryNotBefore:u}, after the server refused the sign-in.", until);

            return MailFetchResult.NotTried(position, $"Not tried until {until:u}: the server refused the sign-in, and the wait before the next attempt is not over.");
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (owned != null) limit.CancelAfter(owned.ReadTimeout);

        try
        {
            using var client = new ImapClient { Timeout = (int)_options.Timeout.TotalMilliseconds };

            await ConnectAsync(client, _options.Imap, limit.Token);

            var folder = await client.GetFolderAsync(folderName, limit.Token);

            // ReadOnly is the guarantee, not merely the intent: opening read-write is what lets a fetch set
            // \Seen as a side effect, which would hide the mail from the other application reading this
            // mailbox for its own domain.
            await folder.OpenAsync(FolderAccess.ReadOnly, limit.Token);

            var rescanned = position.IsInvalidatedBy(folder.UidValidity);
            var from = rescanned ? 0 : position.LastUid;

            var (mails, highest) = owned == null
                ? await ReadNewerAsync(folder, from, includeRaw, limit.Token)
                : await ReadReceivedSinceAsync(folder, from, includeRaw, limit.Token, cancellationToken);

            await SayGoodbyeAsync(client, limit.Token);

            if (_health.Succeeded(key, out var failedBefore, out var wasReported))
                logger?.Log(wasReported ? LogLevel.Information : LogLevel.Debug, "The mailbox could be read again, after {Failures} failed reads in a row.", failedBefore);

            return new MailFetchResult(new MailFetchPosition(folder.UidValidity, highest), mails, rescanned);
        }
        catch (Exception e)
        {
            var kind = MailReadHealth.Classify(e, cancellationToken);

            // Asked to stop is not a failure of the mailbox.
            if (kind == MailReadFailureKind.Cancelled)
            {
                logger?.LogDebug("The read of the mailbox was stopped.");

                return MailFetchResult.Failed(position, e.Message);
            }

            var outcome = _health.Failed(key, credential, kind);
            var level = LevelOf(outcome, kind);

            switch (kind)
            {
                case MailReadFailureKind.Refused:
                    logger?.Log(level, e, "The mailbox refused the sign-in ({Failures} in a row). It is not tried again until {RetryNotBefore:u}.", outcome.Consecutive, outcome.RetryNotBefore);
                    break;
                case MailReadFailureKind.Transient when outcome.Level == LogLevel.Error:
                    logger?.Log(level, e, "The mailbox could not be read {Failures} times in a row.", outcome.Consecutive);
                    break;
                case MailReadFailureKind.Transient:
                    logger?.Log(level, e, "The mailbox could not be read ({Failures} in a row), and is read again at the next poll.", outcome.Consecutive);
                    break;
                default:
                    logger?.Log(level, e, "The mailbox could not be read.");
                    break;
            }

            return MailFetchResult.Failed(position, e.Message) with
            {
                FailureKind = MailConnectionFailure.KindOf(e),
                IsBlip = kind == MailReadFailureKind.Transient && outcome.Consecutive < MailReadHealth.WarnAfter
            };
        }
    }

    /// <summary>
    /// What every row from a read says of the mailbox. The host's own is named by its sign-in, which is what tells two mailboxes on
    /// one host apart; somebody else's is not, since that is often a person's address.
    /// </summary>
    private Dictionary<string, object> LoggedAs(string folder)
    {
        var names = new Dictionary<string, object> { ["MailHost"] = _options.Imap.Host, ["MailFolder"] = folder };
        if (owned == null) names["MailUser"] = _options.Imap.UserName;

        return names;
    }

    /// <summary>How loudly a failed read is logged: somebody else's mailbox warns when it has started to fail and now and then after that.</summary>
    private LogLevel LevelOf(MailReadFailureOutcome outcome, MailReadFailureKind kind)
    {
        if (owned == null) return outcome.Level;

        var first = kind == MailReadFailureKind.Transient ? MailReadHealth.WarnAfter : 1;

        return outcome.Consecutive >= first && (outcome.Consecutive - first) % MailReadHealth.ErrorEvery == 0 ? LogLevel.Warning : LogLevel.Debug;
    }

    private async Task<(List<InboundMail> Mails, uint Highest)> ReadNewerAsync(IMailFolder folder, uint from, bool includeRaw, CancellationToken cancellationToken)
    {
        var uids = Newer(await folder.SearchAsync(SearchFor(from, _options.FirstReadSince), cancellationToken), from);
        var mails = new List<InboundMail>();
        var highest = from;

        foreach (var uid in uids.Take(MaxMessagesPerFetch))
        {
            mails.Add(await ReadAsync(folder, uid, includeRaw, null, cancellationToken));
            highest = uid.Id;
        }

        return (mails, highest);
    }

    /// <remarks>
    /// Stops with what it has when the time or the memory for one read is used up, or when the server fails part-way, so every
    /// read that gets anywhere moves the position. A mail deleted by its owner since the search is passed by.
    /// </remarks>
    private async Task<(List<InboundMail> Mails, uint Highest)> ReadReceivedSinceAsync(IMailFolder folder, uint from, bool includeRaw, CancellationToken limit, CancellationToken stop)
    {
        // Every mail below this was there when the folder was opened, so the search has seen it.
        var firstUnseen = folder.UidNext?.Id ?? 0;
        var since = WholeSecond(owned.ReceivedSince);
        var found = Newer(await folder.SearchAsync(SearchReceivedSince(from, since), limit), from);
        var batch = found.Take(MaxMessagesPerFetch).ToArray();
        var stated = await StatedAsync(folder, batch, limit);

        var mails = new List<InboundMail>();
        var highest = from;
        var read = new MailReadSize(owned.MaxMailBytes);

        foreach (var uid in batch)
        {
            if (stated.TryGetValue(uid.Id, out var mail) && IsTaken(mail, since))
            {
                if (mails.Count > 0 && read.Bytes + (mail.Size ?? 0) > owned.MaxReadBytes) return (mails, highest);

                try
                {
                    mails.Add(await ReadAsync(folder, uid, includeRaw, read.NextMail(), limit));
                }
                catch (MessageNotFoundException e)
                {
                    logger?.LogDebug(e, "A mail was gone from the mailbox before it was read.");
                }
                catch (Exception e) when (mails.Count > 0 && !stop.IsCancellationRequested)
                {
                    logger?.LogDebug(e, "The read of the mailbox ended after {Mails} mails. The next one continues from there.", mails.Count);
                    return (mails, highest);
                }
            }

            highest = uid.Id;
        }

        return (mails, found.Count == batch.Length && firstUnseen > 0 ? Math.Max(highest, firstUnseen - 1) : highest);
    }

    private bool IsTaken(IMessageSummary mail, DateTimeOffset since)
    {
        if (mail.InternalDate < since) return false;
        if ((mail.Size ?? 0) <= owned.MaxMailBytes) return true;

        logger?.LogWarning("A mail of {Bytes} bytes is larger than what is taken, and is left in the mailbox.", mail.Size);

        return false;
    }

    /// <summary>When the server received each mail and how large it says it is.</summary>
    private static async Task<Dictionary<uint, IMessageSummary>> StatedAsync(IMailFolder folder, UniqueId[] uids, CancellationToken cancellationToken)
    {
        if (uids.Length == 0) return [];

        var stated = await folder.FetchAsync(uids, MessageSummaryItems.UniqueId | MessageSummaryItems.InternalDate | MessageSummaryItems.Size, cancellationToken);

        return stated.ToDictionary(x => x.UniqueId.Id);
    }

    private async Task<InboundMail> ReadAsync(IMailFolder folder, UniqueId uid, bool includeRaw, ITransferProgress progress, CancellationToken cancellationToken)
    {
        var message = await folder.GetMessageAsync(uid, cancellationToken, progress);

        return await InboundMailReader.ReadAsync(message, senderVerifier ?? DkimSenderVerifier.Shared, uid.Id, includeRaw ? await RawAsync(message, cancellationToken) : null, cancellationToken);
    }

    private async Task ConnectAsync(IMailService client, MailServerOptions server, CancellationToken cancellationToken)
    {
        await OpenAsync(client, server, cancellationToken);

        if (!string.IsNullOrWhiteSpace(server.UserName)) await SignInAsync(client, server, cancellationToken);
    }

    /// <remarks>
    /// Port zero asks MailKit for the protocol's default, which is why <see cref="MailServerOptions.Port"/>
    /// is nullable rather than carrying a guessed constant per protocol.
    /// </remarks>
    private async Task OpenAsync(IMailService client, MailServerOptions server, CancellationToken cancellationToken)
    {
        try
        {
            if (connector == null) await client.ConnectAsync(server.Host, server.Port ?? 0, SecurityOf(server), cancellationToken);
            else await OpenGuardedAsync(client, server, cancellationToken);
        }
        catch (NotSupportedException e)
        {
            throw new MailConnectionException(MailConnectionKind.TlsFailed, e.Message, e);
        }
    }

    /// <remarks>
    /// The limit is set here because MailKit's own does not cover the TLS handshake over a socket it is given, where a
    /// silent server would hold the call for good. It reports a handshake that was cut off as a failed one.
    /// </remarks>
    private async Task OpenGuardedAsync(IMailService client, MailServerOptions server, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_options.Timeout);

        try
        {
            await OpenOverSocketAsync(client, server, limit.Token);
        }
        catch (Exception e) when (limit.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException($"The server did not answer within {_options.Timeout.TotalSeconds:0.#} seconds.", e);
        }
    }

    private async Task OpenOverSocketAsync(IMailService client, MailServerOptions server, CancellationToken cancellationToken)
    {
        var host = server.Host.Trim();
        var security = RequiredSecurityOf(server);
        var port = server.Port ?? DefaultPort(client is IImapClient, security);
        var socket = await connector.ConnectAsync(host, port, cancellationToken);

        try
        {
            await client.ConnectAsync(socket, host, port, security, cancellationToken);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        if (!client.IsSecure) throw new MailConnectionException(MailConnectionKind.TlsFailed, "The connection is not encrypted.");
    }

    /// <summary>Ends a connection whose work is done, so what the server does with the goodbye does not change what came of it: a mail it took is sent.</summary>
    private async Task SayGoodbyeAsync(IMailService client, CancellationToken cancellationToken)
    {
        try
        {
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception e)
        {
            logger?.LogDebug(e, "The mail server did not answer the goodbye.");
        }
    }

    private static async Task SignInAsync(IMailService client, MailServerOptions server, CancellationToken cancellationToken)
    {
        try
        {
            await client.AuthenticateAsync(server.UserName, server.Password, cancellationToken);
        }
        catch (Exception e) when (e is NotSupportedException || (e is AuthenticationException && !TakesPassword(client)))
        {
            throw new MailConnectionException(MailConnectionKind.SignInNotOffered, e.Message, e);
        }
    }

    /// <summary>Whether an IMAP server that has turned plain sign-in off offers another way to use a password; true for one that has not.</summary>
    private static bool TakesPassword(IMailService client)
        => client is not IImapClient imap
           || !imap.Capabilities.Contains(ImapCapability.LoginDisabled)
           || imap.AuthenticationMechanisms.Any(x => !TokenMechanisms.Contains(x));

    private static readonly HashSet<string> TokenMechanisms = new(StringComparer.OrdinalIgnoreCase) { "XOAUTH2", "OAUTHBEARER", "ANONYMOUS", "EXTERNAL", "GSSAPI" };

    /// <summary>
    /// The UIDs above the read position. IMAP reads <c>n:*</c> as "n up to the highest UID", so when nothing
    /// newer exists the server still answers with the highest one, which would be read again on every poll.
    /// </summary>
    // IMAP's SINCE compares the date alone, so the time of day is dropped rather than half-honoured.
    internal static SearchQuery SearchFor(uint from, DateTime? firstReadSince)
    {
        var newer = SearchQuery.Uids(new UniqueIdRange(new UniqueId(from + 1), UniqueId.MaxValue));

        return from == 0 && firstReadSince.HasValue ? newer.And(SearchQuery.DeliveredAfter(firstReadSince.Value.Date)) : newer;
    }

    /// <summary>
    /// The UIDs above the read position that the server may have received since <paramref name="since"/>. The day before is asked for,
    /// because the server compares dates in a time zone of its own; the time is compared on each mail.
    /// </summary>
    internal static SearchQuery SearchReceivedSince(uint from, DateTimeOffset since)
    {
        var newer = SearchFor(from, null);

        return since > DateTimeOffset.UnixEpoch ? newer.And(SearchQuery.DeliveredAfter(since.UtcDateTime.Date.AddDays(-1))) : newer;
    }

    /// <summary>A server states when it received a mail in whole seconds, so one received in the same second is not before it.</summary>
    private static DateTimeOffset WholeSecond(DateTimeOffset time) => time.AddTicks(-(time.Ticks % TimeSpan.TicksPerSecond));

    internal static IReadOnlyList<UniqueId> Newer(IEnumerable<UniqueId> uids, uint lastUid) => [.. uids.Where(x => x.Id > lastUid).OrderBy(x => x.Id)];

    /// <summary>Connects to the IMAP server and opens the folder read-only; null when that worked, otherwise why not.</summary>
    internal async Task<string> CheckReadAsync(CancellationToken cancellationToken) => (await TestReadAsync(false, cancellationToken)).Error;

    /// <summary>Connects to the SMTP server and signs in without sending anything; null when that worked, otherwise why not.</summary>
    internal async Task<string> CheckSendAsync(CancellationToken cancellationToken) => (await TestSendAsync(cancellationToken)).Error;

    /// <summary>Connects to the IMAP server, signs in and opens the folder read-only, and says what came of it.</summary>
    /// <param name="listFolders">Whether to say which folders the mailbox has.</param>
    /// <param name="cancellationToken">Stops the test.</param>
    internal async Task<MailConnectionResult> TestReadAsync(bool listFolders, CancellationToken cancellationToken)
    {
        if (!CanRead) return NotConfigured("No IMAP server is configured.");

        string[] folders = [];
        try
        {
            using var client = new ImapClient { Timeout = (int)_options.Timeout.TotalMilliseconds };
            await ConnectAsync(client, _options.Imap, cancellationToken);
            if (listFolders) folders = await FoldersAsync(client, cancellationToken);
            var folder = await client.GetFolderAsync(_options.Folder ?? "INBOX", cancellationToken);
            await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
            var count = folder.Count;
            await SayGoodbyeAsync(client, cancellationToken);

            return new MailConnectionResult { Kind = MailConnectionKind.Ok, MailCount = count, Folders = folders };
        }
        catch (Exception e)
        {
            logger?.LogDebug(e, "The mailbox could not be opened.");
            return new MailConnectionResult { Kind = MailConnectionFailure.KindOf(e), Error = e.Message, Folders = folders };
        }
    }

    /// <summary>Connects to the SMTP server and signs in without sending anything, and says what came of it.</summary>
    internal async Task<MailConnectionResult> TestSendAsync(CancellationToken cancellationToken)
    {
        if (!_options.Smtp.IsConfigured) return NotConfigured("No SMTP server is configured.");

        try
        {
            using var client = new SmtpClient { Timeout = (int)_options.Timeout.TotalMilliseconds };
            await ConnectAsync(client, _options.Smtp, cancellationToken);
            await SayGoodbyeAsync(client, cancellationToken);

            return new MailConnectionResult { Kind = MailConnectionKind.Ok };
        }
        catch (Exception e)
        {
            logger?.LogDebug(e, "The SMTP server could not be reached.");
            return new MailConnectionResult { Kind = MailConnectionFailure.KindOf(e), Error = e.Message };
        }
    }

    private static MailConnectionResult NotConfigured(string error) => new() { Kind = MailConnectionKind.Failed, Error = error };

    /// <summary>The folders that can be opened, by full name; empty when the server will not list them, which does not stop one from being read.</summary>
    private static async Task<string[]> FoldersAsync(ImapClient client, CancellationToken cancellationToken)
    {
        if (client.PersonalNamespaces.Count == 0) return [];

        try
        {
            var folders = await client.GetFoldersAsync(client.PersonalNamespaces[0], cancellationToken: cancellationToken);

            return [.. folders
                .Where(x => (x.Attributes & (FolderAttributes.NoSelect | FolderAttributes.NonExistent)) == 0)
                .Select(x => x.FullName)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Take(MaxFoldersListed)];
        }
        catch (ImapCommandException)
        {
            return [];
        }
    }

    /// <remarks>
    /// <c>UseSsl</c> on a port that starts in the clear (587 and 25 for SMTP, 143 for IMAP) means STARTTLS, required —
    /// what those ports speak. Anywhere else it means TLS from the first byte (465, 993).
    /// Without it, TLS is still used whenever the server offers it.
    /// </remarks>
    internal static SecureSocketOptions SecurityOf(MailServerOptions server) => server.UseSsl
        ? StartsInTheClear(server.Port) ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect
        : SecureSocketOptions.StartTlsWhenAvailable;

    /// <summary>As <see cref="SecurityOf"/>, but never without TLS: a well-known port decides how it starts, and only on another port does <c>UseSsl</c>.</summary>
    internal static SecureSocketOptions RequiredSecurityOf(MailServerOptions server)
        => StartsInTheClear(server.Port) || (server.Port is not (993 or 465) && !server.UseSsl) ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect;

    internal static int DefaultPort(bool imap, SecureSocketOptions security)
        => security == SecureSocketOptions.SslOnConnect ? imap ? 993 : 465 : imap ? 143 : 587;

    private static bool StartsInTheClear(int? port) => port is 143 or 587 or 25;

    private static async Task<byte[]> RawAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream();
        await message.WriteToAsync(stream, cancellationToken);
        return stream.ToArray();
    }
}
