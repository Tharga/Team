# Feature: a team's own mailbox (Tharga/Team#674)

## Goal

A team can run its own mailbox on any IMAP/SMTP server. The team mailbox reads it beside the catch-all, and mail that is
the team's own correspondence goes out through the team's own server, in the team's own look. A host can test a
connection before it saves one, and show how each mailbox is doing.

With no provider registered, nothing changes for an existing host.

## Scope

1. **Connections.** One place that connects to a team's server, for reading, sending and testing: the host's or the
   built-in address check, TLS always required, and failures reported as a kind the host can translate. Port 143 with
   `UseSsl` speaks STARTTLS, for every mailbox.
2. **Reading.** `ITeamMailServerProvider` names the teams to read and gives each one's servers. Each mailbox has its own
   position and status, stored where every instance reads them, and removed when the team is purged.
3. **Sending.** `UserMail.SendAsTeam` sends through the team's own server and never falls back to the host's when that
   server fails. `UserMail.TemplateHtml` frames one mail, with a preview through the same renderer.

## Not in scope

- OAuth2 sign-in (XOAUTH2). `MailServerOptions` can gain a token later without breaking anyone, so nothing is prepared now.
- Appending sent mail to the mailbox's Sent folder.
- `SendAsTeam` on `UserMailBatch` and on contact messages. Both stay the host's mail.
- Marking a team's sent mail as bounced from a bounce that arrives in the team's own mailbox.
- Views. The host has its own settings page; no component is added.

## Acceptance criteria

- [ ] With no provider registered, every existing test and behaviour is unchanged (port 143 with `UseSsl` excepted).
- [ ] Two teams with their own mailboxes and one on the catch-all each see only their own mail.
- [ ] A mailbox whose password stops working is reported as `SignInRefused`, backs off, and the others are read as usual.
- [ ] Mail for a team whose SMTP server is down is retried, then fails with the reason, and is never sent from the host's address.
- [ ] A refused address is never connected to, for reading, sending or testing.
- [ ] A team's server that does not offer TLS is refused, for reading, sending and testing, before the password is sent.
- [ ] A mailbox disconnected or changed by the host is picked up on the next poll, also when no catch-all is configured.

## Done when

The criteria above are met by tests, the full suite passes on `net10.0` and `net11.0` with no warnings, the documentation
is updated, and the user has confirmed the feature.
