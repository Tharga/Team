# Email: team mailboxes, the postmaster and invitations

`Tharga.Team.Email` is the mail layer of the toolkit: reading a mailbox over IMAP, sending over SMTP, and the
MIME handling both need. Four things use it:

- **Support cases by email**, in `Tharga.Team.Support`, which now depends on this package.
- **Team mailboxes** — an address per team that receives real mail, described below.
- **Invitation email**, which moved here from `Tharga.Team.Service` in 3.29.
- **[Mail to users](user-mail.md)** — categories, unsubscribe links and a persisted queue, with
  [messages](user-messages.md) and [automatic notices](user-notices.md) on top. New in 4.2.

The package exists so that MailKit, on version 5 since 4.17, reaches only hosts that use mail. `Tharga.Team.Blazor` never references it:
the views depend on contracts in `Tharga.Team` alone.

## The transport

Everything above goes through one transport, `IMailClient`, which never throws: every outcome is a result.

- **Sending:** `OutboundMail` carries the text body, and optionally `BodyHtml` (sanitized by the caller) sent as
  `multipart/alternative`, `Attachments` (`MailAttachment`, with a `ContentId` for an image the HTML shows as
  `cid:`, sent beside it as `multipart/related`), threading headers, a reply address, and `UnsubscribeUrl`, sent as
  `List-Unsubscribe` — with `List-Unsubscribe-Post` for one-click unsubscribing when it is https.
- **Reading:** `InboundMail` carries the envelope and the text, and also `BodyHtml` — **exactly as the sender
  wrote it, not sanitized**; run it through `SafeHtml` before showing it — and `Attachments`
  (`InboundAttachment`: attachments, inline images with their Content-ID, and forwarded mail as `.eml`, with
  file names sanitized). A delivery status notification fills `BouncedMessageId` and `BounceReason`.
- **Who sent it:** every mail read is checked by DKIM. `SenderVerified` is true when a signature verifies, signs
  `From` and the whole body, and its domain is the `From` domain or a parent of it; `SenderDomain` names that
  domain. Keys are looked up in DNS (cached ten minutes, a miss one minute, a lookup cut off after five seconds),
  and anything that goes wrong means not verified. **It vouches for the domain's mail system, not for a person.**
- **A mailbox that could not be read** returns `MailFetchResult.Error` with the server's reason, never the
  password.
- **A failed read is logged by what it is** (Tharga/Team#510), and every row from a read carries the mailbox in its log scope:
  `MailHost`, `MailUser` (the mailbox's own sign-in, which tells two mailboxes on one host apart) and `MailFolder`. A **timeout or
  a dropped connection** is Debug the first two times in a row, since the next poll normally recovers. The third in a row is a
  Warning and the fifth an Error, and then every thirtieth after it, so a blip is not an alert but an outage still is. A **rejected sign-in** is an Error each time it is tried, but is not tried at every poll: the wait doubles
  from a minute up to an hour, and a changed password is tried at once. A read the host asked to stop is not logged at all, and a
  mailbox that reads again after failing says so once: at Information when a failure was logged as a Warning or an Error, otherwise
  at Debug. The wait is kept per mailbox for the process, so it holds across the
  poll-by-poll clients; `MailFetchResult.Deferred` is true for a poll that was skipped, which a poller can leave quiet.
- **`MailOptions`** gained `FirstReadSince`, where a mailbox with no read position starts, and the file limits
  `MaxAttachmentBytes` (25 MB), `MaxAttachmentTotalBytes` (50 MB) and `MaxAttachmentCount` (20).
- **`HtmlText.ToPlainText(html)`** is the plain-text rendering the toolkit uses for HTML: paragraphs kept, list
  items as `- ` lines, quotes as `> ` lines, links as `text (address)`.
- **`IMailBounceHandler`** receives a bounce support read that names no support answer; see
  [Bounces](user-mail.md#bounces).

## Team mailboxes

Every team can receive mail at an address nobody can guess, and a host decides what becomes of it.

```csharp
builder.Services.AddThargaTeamRepository(o =>
{
    o.RegisterTeamRepository<TeamEntity, TeamMember>();   // provides the key and mail stores
});

builder.Services.AddThargaTeamMailbox(o =>
{
    o.Domain = "example.app";                      // every team address is on this domain
    o.Suffix = "-case";                            // {key}-case@example.app (o.Prefix puts a label first; see Addresses)
    o.Mail.Imap.Host = builder.Configuration["Mailbox:Imap:Host"];
    o.Mail.Imap.UserName = builder.Configuration["Mailbox:Imap:UserName"];
    o.Mail.Imap.Password = builder.Configuration["Mailbox:Imap:Password"];
});

builder.Services.AddScoped<IInboundMailContentStore, MyBlobContentStore>();   // where raw mail is kept
```

Without IMAP settings the mailbox issues and rotates addresses but reads nothing. With them, a poller reads the
mailbox, and **refuses to start without an `IInboundMailContentStore`**, naming the interface.

### Addresses

A team's address is `{prefix}{key}{suffix}@{domain}` — for example `8fjgthitwne3-case@example.app`. The key is random,
lowercase letters and digits (twelve by default, about 62 bits), and names no team: an address built from a team
id can be guessed, and then anyone can feed mail into a team. Both the prefix and the suffix are empty unless you set them.

An item inside the team — a case, a ticket — has an address of its own: `{prefix}{key}{suffix}+{itemKey}@{domain}`. The
item key is the host's and is handed back with every mail sent to that address. `ITeamMailboxService.GetItemAddressAsync`
builds it on the team's current key.

#### Changing how addresses look

`Prefix` puts the label first (`o.Prefix = "case-"` gives `case-8fjgthitwne3@example.app`). Changing the format on a
site that has handed addresses out would stop every one of them routing, so list the earlier formats in
`AcceptedFormats`:

```csharp
builder.Services.AddThargaTeamMailbox(o =>
{
    o.Domain = "example.app";
    o.Prefix = "case-";                                          // what is made from now on
    o.AcceptedFormats = [new TeamMailAddressFormat { Suffix = "-case" }];   // what was made before, still understood
});
```

- **Nothing to migrate.** An address is made when it is read, never stored with the key, so the new format applies to
  every team at once, and a retiring key keeps working through its retirement period in either format.
- **Accepted formats are only read, never made.** Every address shown, sent or returned by the service is in the
  configured format. An address is read in the configured format first, then in each accepted one in order; one in
  none is not ours, as before.
- **A format with neither prefix nor suffix** accepts any plain key, as an address always did before either existed.
- **What may be in them.** A prefix or suffix cannot hold `+`, `@` or whitespace, which are part of the address's own
  syntax; startup says so rather than leave addresses that never route. The key is letters and digits only, so a
  hyphen in a prefix or suffix cannot be mistaken for part of a key.

#### A team's own prefix

A team can have its address read as its own: `{teamprefix}-{key}{suffix}@{domain}`, for example
`northschool-8fjgthitwne3@example.app`. It is **off unless you allow it**, because the word a team picks appears on your
domain:

```csharp
builder.Services.AddThargaTeamMailbox(o =>
{
    o.Domain = "example.app";
    o.AllowTeamPrefix = true;
});
```

- **Set under `mailbox:manage`**: `ITeamMailboxService.SetPrefixAsync(teamKey, prefix)`, audited, or *Change prefix* in
  `TeamMailAddressView`. Null or empty clears it, back to your `Prefix`. Setting one issues the team's first key when it
  has none. `TeamMailAddresses.Prefix` is the team's prefix and `PrefixMaxLength` the longest it may be (0 when you have
  not allowed prefixes).
- **The shape**: lowercase letters, digits and hyphens, starting and ending with a letter or digit, at most 32
  characters and short enough that the part before the `@` stays within 64. What is typed is trimmed and lowercased.
  `TeamMailPrefix` checks it, so a host's own form can check the same.
- **It takes the place of your `Prefix`** in every address the service returns (the primary, a retiring secondary and
  item addresses); your `Suffix` stays.
- **Routing goes by the key.** With prefixes allowed, any `{word}-{key}` address reaches the team whose key it is,
  whatever the word, so **changing a prefix strands nothing**: addresses with the previous one keep working for as long
  as the key does. To have an old address stop working, rotate the key. An address read this way whose key nobody
  holds is not taken as ours, so the envelope's next address decides, as for any address that is not ours.
- **Storage.** `ITeamMailKeyStore.GetPrefixAsync` and `SetPrefixAsync`; `Tharga.Team.MongoDB` keeps the prefix on the
  team's key document, written apart from the keys so it can neither undo a rotation nor make one fail. A store of your
  own written before team prefixes keeps compiling: it has none, and refuses to keep one.
- **Turning it off again** gives every team your format back, and addresses made with a team's prefix no longer route.
  The prefixes are kept for when it is turned on.

### Rotating

A team holds at most two keys: the **primary**, used for everything new, and a **secondary**, still accepted until
it retires.

- `EnsureKeyAsync` issues the first key, and does nothing when the team has one. Two instances issuing at the same
  moment end with one key.
- `RotateKeyAsync` makes a new primary and keeps the old one as the secondary for `RetirementPeriod` (default 90
  days). A secondary from an earlier rotation retires at once.
- `RotateKeyRetiringPreviousAsync` makes a new primary and **retires the old one at once**, for an address that
  leaked or attracts spam: the team keeps no secondary, and mail to the old address goes to the postmaster as
  `RetiredKey` from that moment. It is a method of its own, under the same `mailbox:manage`, so the audit shows the
  old address was stopped at once rather than retired after the period.
- Mail to a secondary still reaches the team, marked `RetiringKey` with the retirement date, so the team can tell
  the sender the new address in time.
- Retired keys are kept, never reissued: mail to an old address reaches the postmaster, never a team that drew the
  same key later.
- **Host code can issue a key on its own authority** through `ITeamMailboxProvisioning` — when a feature is switched
  on, or to show an item's address to whoever may read the item. It is an *internal* service: it checks nothing, so
  it is never injected into a component, and a host calls it only behind a check of its own.

### Receiving

**One catch-all mailbox receives everything.** No team needs a mailbox to be provisioned or rotated; the whole
domain lands in one, and each message is routed by the address it was actually **delivered** to —
`Delivered-To`, `X-Original-To`, `Envelope-To`, most trustworthy first — never the `To` header, which a forward or
a BCC does not reflect.

| Delivered to | Goes to | `MailRouteReason` |
|---|---|---|
| A team's primary key | That team | `PrimaryKey` |
| A team's secondary key, before it retires | That team, marked | `RetiringKey` |
| A retired key | The postmaster | `RetiredKey` |
| A key nobody holds, or no address of ours | The postmaster | `UnknownAddress` |

A team can also have [a mailbox of its own](#reading-it), read beside this one. Everything in it is the team's, with the
reason `OwnMailbox`.

**Nothing is dropped.** A mail that reached an organisation's address may already count as received by it, even at
a retired or mistyped address, so whatever no team claims is kept by the postmaster.

**Each delivery is kept once**, however many instances read the mailbox and however often. A mail's id is derived
from its Message-Id and the address it was delivered to — one mail sent to two teams is two deliveries — and the
store refuses an id it already holds. Unlike the support event ledger, this does not expire.

**A mail that cannot be kept is retried, not skipped.** The raw message is saved first and the mail recorded after,
so a crash in between leaves only content that the next read overwrites. If either fails, the poller stops just
before that mail and reads it again next time; the mails before it in the batch are kept.

The mailbox is only ever read: nothing is marked, moved or deleted on the server.

**A forwarding catch-all names its own mailbox first.** A catch-all that forwards to a mailbox — cPanel's *Default
Address*, for example — writes that mailbox into `Delivered-To` and keeps the address the sender wrote in
`Envelope-To`. Routing reads every delivery header and skips any address that is not a team's, so the mail still
reaches its team; and for mail no team claims, the postmaster records the first address on your domain that is not
the catch-all mailbox itself (`TeamMailboxOptions.Mail.Imap.UserName`), so staff see who the sender meant.

Setting one up:

- Point the domain's catch-all at one mailbox, and give that mailbox's IMAP settings to `TeamMailboxOptions.Mail`.
- Turn off any automatic folders for plus-addressing (`name+tag@`) on that mailbox: item addresses use `+`, and the
  poller reads one folder (`Mail.Folder`, `INBOX` by default).
- Send a test mail to an address nobody owns and check that the postmaster shows that address, not the mailbox's.

### Health

`ITeamMailboxHealth.CheckAsync` connects to the catch-all mailbox and opens its folder read-only, and returns a
`MailboxHealth` (`IsConfigured`, `IsReachable`, `Error`) without throwing. Put it on your health endpoint: the
poller only logs a failed read, so a wrong password otherwise shows as mail that never arrives. It covers the catch-all
alone; for a team's own mailbox, ask for [its status](#its-status). A failed check is logged at Debug only, since the result
already says what is wrong.

### A team's own mail server

A team may have a mail server of its own, such as `registry@example.org` on any IMAP server. You keep its settings and
password. The toolkit tests them, reads the mailbox into the team's mail, and sends the team's own mail through the server.

#### Testing the settings

Test the settings before you save them, so whoever types them is told what is wrong with them:

```csharp
builder.Services.AddThargaTeamMailServers();
```

```csharp
// ITeamMailServerService, checked against mailbox:manage in the team
var mail = new MailOptions { Folder = "INBOX" };
mail.Imap.Host = "imap.example.org";
mail.Imap.UserName = "registry@example.org";
mail.Imap.Password = password;

var result = await mailServers.TestReadAsync(teamKey, mail);   // TestSendAsync does the same for mail.Smtp
if (!result.Success) ShowReason(result.Kind);
```

- **Neither test throws for a server that does not work.** `MailConnectionResult.Kind` says what happened, for you to
  translate, and `Error` is the server's own message.
- **`TestReadAsync`** connects, signs in and opens the folder read-only. `MailCount` is how many mails it holds and
  `Folders` which folders exist, also when the one asked for is not among them.
- **`TestSendAsync`** connects and signs in, and sends nothing.
- **Nothing is stored.** The settings and the password are yours to keep, and the password reaches neither the log nor the audit.

| `MailConnectionKind` | What to tell the person |
|---|---|
| `Ok` | It works |
| `HostNotFound` | No server has that name |
| `Unreachable` | The server did not answer, or may not be connected to |
| `TlsFailed` | No encrypted connection: the server offers none, or its certificate is not accepted |
| `SignInRefused` | The user name or password is wrong |
| `FolderNotFound` | The mailbox has no such folder |
| `SignInNotOffered` | The server does not take a user name and password |
| `Failed` | Anything else; see `Error` |

#### How it is connected to

**TLS is always required** for a team's server, and is in place before the password is sent. Ports 993 and 465 use it from
the first byte, 143, 587 and 25 switch to it with STARTTLS. On any other port `UseSsl` chooses between the two. It never
means a connection without encryption.

**Only the public internet is connected to**, because a team types the server's name and your application makes the
connection. A name that resolves to a private address, to the machine itself or to a cloud platform's own services is
refused. The name is resolved once and the checked address is the one connected to. A refusal reads as `Unreachable` with the
same message as a server that does not answer, and the reason is in the log alone.

If your teams use a mail server on your own network, open the connection yourself. **This replaces the check above**, so
allow only what you mean to:

```csharp
builder.Services.AddThargaTeamMailServers(o => o.ConnectTeamServer = async (host, port, cancellationToken) =>
{
    var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
    var allowed = addresses.FirstOrDefault(MayBeConnectedTo) ?? throw new InvalidOperationException("Not an allowed mail server.");

    var socket = new Socket(allowed.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
    try
    {
        await socket.ConnectAsync(allowed, port, cancellationToken);   // the address that was checked, not the name
        return socket;
    }
    catch
    {
        socket.Dispose();
        throw;
    }
});
```

It is used for teams' servers only, never for the host's own mailboxes, and for reading, sending and testing.
`AddThargaTeamMailServers` needs `AddThargaTeamMailbox`, which registers the scopes; without it every call is refused.

#### Reading it

Tell the toolkit which teams have a mailbox, and how to sign in to each:

```csharp
builder.Services.AddThargaTeamMailbox(o => o.Domain = "example.app");   // with or without a catch-all
builder.Services.AddThargaTeamMailServers<MyMailServers>();
```

```csharp
public class MyMailServers(IMyMailSettings settings) : ITeamMailServerProvider
{
    public async Task<IReadOnlyList<string>> ListReadingTeamsAsync(CancellationToken cancellationToken)
        => await settings.TeamsWithMailboxAsync(cancellationToken);

    public async Task<TeamMailServer> GetAsync(string teamKey, CancellationToken cancellationToken)
    {
        var saved = await settings.GetAsync(teamKey, cancellationToken);
        if (saved == null) return null;

        var mail = new MailOptions { Folder = saved.Folder };
        mail.Imap.Host = saved.Host;
        mail.Imap.UserName = saved.UserName;
        mail.Imap.Password = saved.DecryptPassword();

        return new TeamMailServer { Mail = mail, ReadSince = saved.ConnectedAt };   // UTC
    }
}
```

- **Every mail is the team's**, whatever address it was sent to: nothing is routed by key and nothing goes to the
  postmaster. It is listed, opened and handled as the team's other mail, with `MailRouteReason.OwnMailbox`.
- **Only mail received after `ReadSince` is taken**, by the time the server received it, so what the mailbox already held does
  not become work. Setting an earlier time afterwards does not fetch the older mail.
- **Your provider is asked on every poll.** A mailbox that is connected, changed or disconnected is picked up at the next one,
  without a restart. Another server, user or folder is another mailbox, and is read from `ReadSince`. List a team only while
  it is to be read, so leave out one you have suspended or removed.
- **It holds credentials and checks nobody.** Never inject `ITeamMailServerProvider` into a component, a controller or an MCP
  provider.
- **An item address works here too.** `registry+case42@example.org` gives the `ItemKey` `case42`, when the address without the
  item is the mailbox's own: its user name, `FromAddress`, or an alias you list in `SendAs`.
- **The mailbox is only read.** Nothing is marked, moved or deleted on the server.
- **Each mail is kept once for each team**, however many instances read. One mail in two teams' mailboxes is kept for both.

It needs an `IInboundMailContentStore` of yours, as the catch-all does, and an `ITeamMailServerStateStore`, which
`Tharga.Team.MongoDB` registers (collection `TeamMailServerState`). The application does not start without them.

**One mailbox does not hold up another.** Each is read on its own, apart from the catch-all:

| `TeamMailServerOptions` | Default | |
|---|---|---|
| `PollInterval` | 1 minute | How often each mailbox is read. `MailOptions.PollInterval` is not used |
| `MaxParallelReads` | 10 | How many mailboxes one instance reads at once |
| `ReadTimeout` | 2 minutes | How long one read may take. What was read by then is kept, and the next read goes on from there |

- **After a refused sign-in** the mailbox is tried again after a minute, then after longer and longer, up to an hour. A changed
  password is tried at the next poll.
- **A mail over 100 MB is not taken.** It stays in the mailbox, and the log says so.
- **A team's failing mailbox is logged as a warning**, never as an error, since it is the team's to fix. A timeout or a dropped
  connection warns from the third in a row.

#### Its status

```csharp
// ITeamMailServerService, checked against mailbox:read in the team
var status = await mailServers.GetReadStatusAsync(teamKey);   // null when the team has no mailbox of its own
if (status?.IsFailing == true) ShowReason(status.LastFailure.Value);
```

`LastReadAt`, `LastFailedAt` and `LastFailure` are the same whichever instance you ask. While nothing changes they are
written every five minutes, so they can be that far behind. A mailbox that starts to fail, or works again, shows at once.

Removing a team removes its positions and status with the rest of its mail.

#### Sending through it

New in 4.25. Mark a [mail to a user](user-mail.md#queuing-mail-from-server-code) as the team's own, and it goes out through the
SMTP server your provider gives for the team, from the team's address:

```csharp
// In GetAsync of your ITeamMailServerProvider
mail.Smtp.Host = saved.SmtpHost;
mail.Smtp.UserName = saved.UserName;
mail.Smtp.Password = saved.DecryptPassword();
mail.FromAddress = "registry@example.org";
mail.FromName = "The Registry";
```

```csharp
// Server code that has checked that the caller may write for the team
await queue.QueueAsync(new UserMail
{
    RecipientUserKey = userKey,
    Category = UserMailCategories.ServiceKey,
    Subject = "Your application is approved",
    BodyHtml = "<p>You can collect it on Monday.</p>",
    TeamKey = teamKey,
    SendAsTeam = true
}, cancellationToken);
```

- **Only mail you mark goes this way.** A mail that merely names a team, such as an invitation to it, is still the application's.
- **The sender is the team's `FromAddress`**, under the mail's `FromName` or the team's. The category's sender is not used, and
  there is no Reply-To unless the mail names one, so a reply reaches the team.
- **It is never sent from your address because the team's server failed.** A server that is down, refuses the sign-in or offers no
  TLS, settings that cannot be read, and settings without a `FromAddress` are tried again and then given up, with the reason in
  the [mail log](user-mail.md#the-mail-log).
- **A team without an SMTP host sends through your server**, as before. So does every team when no provider is registered.
- **A server that is down is tried once each time the queue is gone through**, so that team's mail does not hold up everybody else's.
- **Everything else is as for other mail**: the recipient's choices, the unsubscribe link, and outside production the
  [outbound mail policy](implementation-guide.md#mail-outside-production).

| `TeamMailServerOptions` | Default | |
|---|---|---|
| `SendTimeout` | 2 minutes | How long sending one mail may take in all, at most half of `UserMailOptions.Lease`. The queue waits meanwhile |

- **Your own SMTP server must be set up too.** Until `UserMailOptions.Mail` has one, nothing is taken from the queue, a team's mail
  included. `SendNowAsync` does not wait for that.
- **Nothing is copied to a Sent folder**, and a bounce arrives in the team's own mailbox, where it is read as any mail and does not
  mark the sent one as bounced.
- **One mail to many** (`UserMailBatch`) and contact mail cannot be sent as a team.

To send it in the team's look, and to show it before it goes, see [A frame for one mail](user-mail.md#a-frame-for-one-mail).

### What a host does with the mail

Nothing is registered anywhere automatically. `ITeamMailboxService` lists a team's mail, opens one, returns its
raw content, and records what became of it with `SetOutcomeAsync(teamKey, mailId, outcome, owner)` — an outcome and
an owner in the host's own terms (`"registered"`, a case id). Recording `null` returns the mail to the unhandled
list. Who handled it and when is kept.

`ITeamMailNotifier` raises `MailUpdated` for every mail received, handled, routed, archived or restored
(`TeamMailChange` `Received`, `Handled`, `Rerouted`, `Archived`, `Restored`; the postmaster's own changes carry no
team). It is a singleton raised in this process only, outside any circuit: a component marshals with `InvokeAsync`,
and a host with several instances relays it over its own backplane. It carries no content — a handler reads the mail
back through the service, where access is checked.

**Several instances and the postmaster.** The mail the postmaster holds belongs to no team, so a change to it has no
team group to be relayed to; send it to the staff who may read the postmaster (`mailbox:postmaster:read`) instead.
Which changes those are is `TeamMailUpdatedEventArgs.AffectsPostmaster`: a change with no team (mail taken in,
archived or restored) **and a routing**, which names the team the mail went to and takes it off the postmaster's list.
Testing the team key for null alone leaves a routed mail on every other instance's page.

```csharp
// On every instance: send what changed here to the staff on the other instances.
notifier.MailUpdated += (_, e) =>
{
    if (e.AffectsPostmaster) _ = backplane.SendToPostmasterReadersAsync();
};
```

```razor
@* On a page showing the postmaster; when the backplane delivers the message, ask the view to read again *@
<PostmasterView @ref="_postmaster" />

@code {
    private PostmasterView _postmaster;

    private Task OnPostmasterChangedAsync() => _postmaster.RefreshAsync();
}
```

`RefreshAsync()` reads the list and the count again through `IPostmasterService`, so nothing in the message is trusted
and a missed or repeated message does no harm. An open card keeps what it opened. Do not answer a relayed message with
`ITeamMailNotifier.Notify` while also relaying from `MailUpdated`: the notification would be relayed again.

### Content

The toolkit keeps the envelope — sender, recipients, subject, Message-Id, route — and hands the **raw message**
(`.eml`) to `IInboundMailContentStore`, which the host implements: blob storage, a file share. Nothing large
reaches the toolkit's database. `SaveAsync` must overwrite: the same delivery read twice saves the same content
under the same id.

### Scopes

| Scope | Kind | Grants |
|---|---|---|
| `mailbox:read` | Team | List and open the team's mail, see its addresses |
| `mailbox:handle` | Team | Record what became of a mail |
| `mailbox:manage` | Team | Issue and rotate the team's address (retiring the old one at once if asked), set its own prefix, and test its own mail server |
| `mailbox:postmaster:read` | System | List and open mail no team owns, and its files |
| `mailbox:postmaster:manage` | System | Route such a mail to a team, or archive and restore it |

Three team scopes, because three different people use a mailbox: someone handling mail every day should not
rotate the address every sender knows. Their access levels are the host's — `ReadAccessLevel` and
`HandleAccessLevel` default to User, `ManageAccessLevel` to Administrator, and `null` registers a scope grant-only,
held only through a role.

## The postmaster

Mail no team owns. `IPostmasterService` is a system service: no team scope reaches it, because unrouted mail may
hold any team's material.

- **The listing is deliberately thin** — sender, subject, time and reason, and for an archived mail when and by
  whom — enough to decide what to open.
- **Opening is the audited act.** `OpenAsync`, `GetContentAsync`, `GetBodyAsync` and `OpenAttachmentAsync` are
  recorded every time, under `mailbox:postmaster:read`.
- **`RouteAsync(mailId, toTeamKey)` delivers a mail to a team**, marked `Rerouted`. It refuses a team that does not
  exist, and a mail someone else already routed returns `null`. The parameter is not `teamKey` because the team is
  where the mail goes, not who is asking: routing is authorized by the system scope alone.
- **Retention:** mail the postmaster holds longer than `PostmasterRetention` (default 90 days) is deleted with its
  content, archived or not, and every deletion is recorded.

When a team is removed, its mailbox goes with it: its mail, the content kept for it, and its keys.

### Held and archived

A mail the postmaster holds waits for someone to route it — or to put it away without routing it: spam, a mail sent
by mistake, one already dealt with elsewhere.

- **`ArchiveAsync(mailId)`** records the outcome `PostmasterMailOutcome.Archived` (`"archived"`) on the mail, with
  `HandledAt` and `HandledBy` — the archiver's name as it was then — and announces `TeamMailChange.Archived`. The mail
  leaves `ListAsync()` and `GetCountAsync()`, and stays the postmaster's: it can still be opened, read, restored and
  routed, and it goes with the same retention as the rest.
- **`RestoreAsync(mailId)`** clears the outcome, who and when, puts the mail back among the held mail and announces
  `TeamMailChange.Restored`.
- **Both are idempotent and take `mailbox:postmaster:manage`**, recorded as changes. Archiving an archived mail, or
  restoring a held one, returns it unchanged and announces nothing; a mail routed to a team, or one the postmaster no
  longer holds, returns `null` — neither works on a team's mail.
- **Routing an archived mail** delivers it as any other: the outcome is cleared on the way, so the team receives it
  unhandled.
- **`ListAsync(PostmasterMailState state, cursor, pageSize)`** lists `Held` or `Archived` mail. Both are ordered by
  when the mail was received, newest first, with the same cursor — archived mail is not ordered by when it was
  archived; each summary says when (`PostmasterMailSummary.ArchivedAt`) and by whom (`ArchivedBy`). `ListAsync()`
  without a state is the held mail, as before.

### Reading a mail

A view cannot parse a mail itself, so the postmaster reads it for one:

- **`GetBodyAsync(mailId)`** returns a `ReceivedMailBody`: `Text` (the text part, or the formatting rendered as
  text), `Html` (the formatting through `SafeHtml` — formatting, web and mail links, remote images replaced by their
  alt text, `cid:` references kept; null when there is none), `Attachments` (every file as a `SupportAttachment`:
  attachments, inline images and forwarded mail as `.eml`, signatures left out, each `Id` its position counted
  from 1) and `Images` (the inline images the formatting names, of a type a browser shows without running anything,
  up to `ReceivedMailBody.MaxInlineImageBytes`, 2 MB, to show in place). Nothing is cut: quoted history stays,
  since the point is to find out whose the mail is. Null when the postmaster holds no such mail or its content is
  no longer kept.
- **`OpenAttachmentAsync(mailId, attachmentId)`** returns one file as a `SupportAttachmentContent` for the caller to
  dispose, or null. Serve it as `SupportAttachmentContentTypes.ServedAs` says, never as the declared type.

A host with its own REST surface adds endpoints for listing by state, archiving, restoring, the body and a file,
each calling `IPostmasterService` so the scope and the record apply.

## Views

Both are in `Tharga.Team.Blazor` and take a `TimeTemplate` to render moments the host's way.

- **`PostmasterView`** — reads like the support mailbox. A switch shows the **Held** or the **Archived** mail; each
  mail is an expandable card whose header shows the subject (or "(no subject)"), the sender, when it arrived, why it
  reached the postmaster and, once archived, when and by whom. **Opening a card is the audited open**, once per mail
  however often the list is read again: it shows who the mail went to (From, To, Cc, Delivered to, Received) and the
  message as a conversation bubble — the sender, when it was written, the formatting sanitized with its own images in
  place, or the text as paragraphs — with its files to open or save through `OpenAttachmentAsync`. Inside a held mail
  it is routed to a team chosen from a list (when the reader may list teams) or typed, or **archived** after a
  confirmation; an archived mail is **restored**. A reader who may read but not decide is told so.
  `ShowTitle` (default `true`) shows the title and the count of held mail; set it to `false` when the view sits in a
  tab whose header shows the count from `GetCountAsync()`. `RefreshAsync()` reads the list again for a host that
  hears of a change on another instance; the in-process notifier is listened to as before.
- **`TeamMailAddressView`** — the selected team's address with a copy button, a retiring address as a warning with
  its date, and changing the address only after a confirmation that says senders must be told. The confirmation
  offers to stop the current address at once, with a warning that mail to it will no longer reach the team. Where
  you allow team prefixes, it shows the team's prefix with *Change prefix*, a dialog that offers OK only for a prefix
  of the right shape. `AllowChange` hides creating and changing for a reader without `mailbox:manage`.

A reader without the grant sees a refusal, never the data. Texts are in `PostmasterViewText` and
`TeamMailAddressViewText`.

## Invitation email

`AddThargaEmailInvitations()` registers the SMTP invitation sender. Settings are `EmailOptions`, from
`o.Email` on the Blazor options as before, or passed to the call:

```csharp
builder.Services.AddThargaEmailInvitations(o =>
{
    o.SmtpHost = "smtp.example.com";
    o.FromAddress = "hello@example.com";   // an address a reply reaches
});
```

It sends through the same transport as everything else, obeys the outbound mail policy, and throws when the server
refuses, so the invite dialog can tell the inviter. A sender the host registered itself — `AddEmailService<T>()` —
still wins, whichever is registered first.

**With [mail to users](user-mail.md#invitations) registered, this sender is replaced**: invitations are recorded in
its outbox, sent from `UserMailOptions.Mail` in one immediate attempt, marked bounced when they come back, and
shown in the invited person's mail history. `AddThargaEmailInvitations()` is then unnecessary.

## Moving to 4.17

- **The package is on MailKit 5.** Its own API is unchanged, and no MailKit or MimeKit type is part of it.
- **Check your other mail dependencies.** MimeKit 5 ships no `MimeKit.dll`; its code is in `MimeKit.Core`, and DKIM,
  S/MIME and PGP are in `MimeKit.Cryptography`. A package of your own, or one you take, that was built on MailKit or
  MimeKit 4 still restores and builds without errors. Then it fails at run time with
  `FileNotFoundException: MimeKit, Version=4.x` the first time it sends or parses mail.
  - Move those dependencies to MailKit or MimeKit 5 as well.
  - If one cannot move yet, stay on 4.16 until it can. 4.16 has everything else up to this release.
- **A direct reference to MailKit 4** in your own project now fails the restore with a package downgrade error
  (NU1605). Raise it to 5, or remove it if it was only there for Tharga.Team.Email.

## Moving to 4.2

Coming from 3.x, follow *Migrating to 4.0* in the [implementation guide](implementation-guide.md) first.

- **`OutboundMail`, `InboundMail` and `MailFetchResult` gained trailing positional parameters** — `OutboundMail`:
  `Attachments`, `BodyHtml`, `UnsubscribeUrl`; `InboundMail`: `BouncedMessageId`, `BounceReason`,
  `SenderVerified`, `SenderDomain`, `Attachments`, `BodyHtml`; `MailFetchResult`: `Error`. Recompile; code that
  deconstructs them positionally adds the new elements.
- **`InboundMail.BodyHtml` is raw.** Sanitize it before showing it anywhere.
- **`InboundMail.HadAttachments`** is true when files were present, whether or not they were carried in
  `Attachments`; mail read from a mailbox now carries them.
- **Every mail read is DKIM-checked over DNS**, so a host reading mail needs outbound DNS. Without it nothing is
  verified and nothing breaks.
- **Dependencies:** the package adds `DnsClient` and `AngleSharp`, takes the ASP.NET Core framework reference
  privately (Data Protection and the unsubscribe route of mail to users), and no longer lists
  `Microsoft.Extensions.Logging.Abstractions` and `Microsoft.Extensions.Options`, which the framework provides.
- **With `AddThargaUserMail`, invitations go through mail to users** — see above.

### The postmaster

- **`IPostmasterService` gained five members**: `ListAsync(PostmasterMailState, cursor, pageSize)` (an overload, so
  code compiled against `ListAsync(cursor, pageSize)` keeps running), `ArchiveAsync`, `RestoreAsync`, `GetBodyAsync`
  and `OpenAttachmentAsync`. A host implementing or decorating it adds them; one with its own REST surface adds the
  endpoints.
- **`GetCountAsync()` and `ListAsync()` leave archived mail out.** Nothing is archived until someone archives it, so
  existing data counts as before.
- **`ITeamMailStore` gained three default members** — `ListUnroutedAsync(PostmasterMailState, …)`,
  `ArchiveUnroutedAsync` and `RestoreUnroutedAsync`. A host's own store keeps compiling, lists held mail through its
  old method, and refuses archiving with `NotSupportedException` until it implements them. It should also leave
  archived mail (outcome `"archived"`) out of `ListUnroutedAsync(cursor, pageSize)` and `CountUnroutedAsync`, and
  clear the outcome, `HandledAt` and `HandledBy` in `RouteAsync`. The built-in store does all of it.
- **`TeamMailChange` gained `Archived` and `Restored`**, after the existing values; a `switch` over it handles them.
- **`PostmasterMailSummary` gained `ArchivedAt` and `ArchivedBy`; `ReceivedMailBody` and `ReceivedMailImage` are new.**
  `InboundMailItem.HandledBy` on an archived mail is the archiver's name, where on a team's mail it is the subject of
  whoever recorded the outcome.
- **MongoDB:** the `InboundMail` collection gains the index `TeamKey_Outcome_ReceivedAt` (team, outcome, received time
  descending, mail id), created at start-up like the others.
- **`PostmasterView`** lists cards rather than buttons, opens a mail when its card opens, and calls `ListAsync(state, …)`
  and `GetBodyAsync`; a host whose tests click a subject button to open a mail clicks the card instead. It takes
  `ShowTitle` and offers `RefreshAsync()`. The texts are in `PostmasterViewText`; translate the new keys —
  `team.mailbox.postmaster.state.label` ("Which mail"), `.state.held` ("Held"), `.state.archived` ("Archived"),
  `.noneArchived` ("No mail has been archived."), `.archived.by` ("Archived by {0}"), `.archived.when` ("Archived"),
  `.archive` ("Archive"), `.confirmArchive.title` ("Archive this mail?"), `.confirmArchive.body` ("The mail goes to
  no team. It moves to the archived mail, where it can be restored until it is deleted with the rest."),
  `.confirmArchive.accept` ("Archive"), `.confirmArchive.cancel` ("Cancel"), `.archived` ("The mail was archived."),
  `.restore` ("Restore"), `.restored` ("The mail is back among the held mail."), `.noText` ("The mail has no
  text."), `.contentUnavailable` ("What the mail said is no longer kept."), `.manageNotPermitted` ("You may read this
  mail, but not route, archive or restore it.") and `.noSuchTeam` ("No team has that key."). The files reuse the
  `team.support.attachments.*` keys. No existing key was reworded.

## Moving to 3.29

> [!IMPORTANT]
> **The built-in SMTP invitation sender moved to `Tharga.Team.Email`.** Setting `o.Email` no longer registers a
> sender by itself. Install `Tharga.Team.Email` and call `builder.Services.AddThargaEmailInvitations();`. Until
> you do, startup logs a warning and invitations are offered as a link to copy. A custom `ITeamEmailSender` needs
> no change.

- **`SmtpTeamEmailSender` is gone.** It lived in `Tharga.Team.Service` and used `System.Net.Mail`; the replacement
  uses MailKit. Code that referenced the type directly registers `AddThargaEmailInvitations()` instead.
- **The mail transport moved** from `Tharga.Team.Support.Email` to the namespace `Tharga.Team.Email`, and
  `ISupportMailClient` is now `IMailClient`. Support configuration (`SupportCaseOptions.Email`) is unchanged apart
  from the namespace of `MailOptions`.
- **`UseSsl` on port 587 or 25 now means STARTTLS, required**, as it did for the old invitation sender. The support
  transport used to try TLS from the first byte there and could not connect; elsewhere (465, 993) nothing changes.
