# Plan: a team's own mailbox (Tharga/Team#674)

Status: `[x]` done, `[~]` in progress, `[ ]` not started.

## 0. Start

- [x] Issue claimed, branch `feature/674-team-mailbox` from `master`.
- [x] Package updates in their own commit: MailKit and MimeKit.Cryptography 5.2.0 (security fixes in IMAP and MIME parsing),
      AngleSharp 1.11.3, HtmlSanitizer 11.0.103, Tharga.MongoDB 2.24.0, Anthropic 13.25.0. Held as before, each with its
      reason in the project file: the 11.x Microsoft packages on `net10.0`, Swashbuckle 11 on `net10.0`,
      Serilog.AspNetCore 11, Microsoft.CodeAnalysis.CSharp.
- [x] Plan confirmed by the user, with the decisions below.

## Part 1. Connections and the connection test

- [x] `MailClient.SecurityOf`: 143 joins 587 and 25 (STARTTLS, required, when `UseSsl` is on).
- [x] `MailConnectionKind` and `MailConnectionFailure.KindOf`, looking through what an exception wraps.
- [x] `MailConnectionResult`: kind, server message, number of mails, folders (at most 500).
- [x] `GuardedMailConnector`, which `MailClient` takes optionally: with none it connects as before. With one, TLS is always
      required (`RequiredSecurityOf`). The limit on connecting is ours: MailKit's timeout does not cover the TLS handshake over
      a socket it is given, so a silent server held the call for good.
- [x] `AddThargaTeamMailServers(o => ...)` with `ConnectTeamServer`, and `PublicMailServerConnector` when the host sets none.
      Part 2 adds the overload with the provider.
- [x] A refused address is `Unreachable`, with the same message as a silent server. The reason is in the log.
- [x] `ITeamMailServerService.TestReadAsync` and `TestSendAsync`, behind `mailbox:manage`. The whole test has the time of one
      operation.
- [x] Found on the way and fixed: a goodbye the server did not answer turned finished work into a failure. For a sent mail
      that meant it was sent again. `MailClient.SayGoodbyeAsync` now ends every connection.
- [x] Checked once by hand against public servers, without signing in: TLS from the first byte and STARTTLS both connect
      through the built-in connector; expired, self-signed, wrong-host and untrusted-root certificates are all refused.
- [x] Version 4.24 note, `team-email.md`, `Tharga.Team.Email/README.md`.
- [x] Clean build without warnings, 21,088 tests passed on both frameworks, committed.
- [~] The user tests it.

## Part 2. Reading

- [ ] `ITeamMailServerProvider` and `TeamMailServer`, marked as host contracts: they carry credentials, so no component,
      controller or MCP provider injects them.
- [ ] `ITeamMailServerStateStore`, a new port with a MongoDB implementation: one document per team and mailbox with the
      position, last success, last failure and its kind (enum by name, unique index). A new port rather than new members
      on `ISupportMailPositionStore`, which would break its implementers.
- [ ] `MailRouteReason.OwnMailbox`, added last. `InboundMailId` includes the team for such a mail; the catch-all's ids do
      not change.
- [ ] The receiver takes a mail for a known team: no routing, never the postmaster, `+item` kept as `ItemKey` only from an
      address on the mailbox's own domain, so somebody else's `+tag` in Cc is not taken for one.
- [ ] `ReadSince` by the server's received time: search from the day before, then compare the received time. The position
      moves past what was skipped.
- [ ] The poller: asks the provider on every poll, reads a bounded number at once, one timeout per mailbox, and never
      starts a mailbox that is still being read, so a slow one delays only itself. Runs without a catch-all.
- [ ] Our own timeout on a mailbox counts as a failure of that mailbox, not as a cancelled read.
- [ ] Back-off keyed by team as well, so two teams on one mailbox do not reset each other's.
- [ ] Status per mailbox, readable from any instance. A success with nothing new is written at most every few minutes.
- [ ] Purging a team removes its positions and status.

## Part 3. Sending and the frame

- [ ] `UserMail.SendAsTeam`: refused when queued without a `TeamKey`, for a contact mail, or with an outbox that does not
      declare it keeps the flag (as `PurgesSensitiveBody` does), since a lost flag would send it from the host.
- [ ] The dispatcher: policy first, then the team's server. The team's address with the mail's own name, or the team's.
      The category's sender is not used. No `ReplyTo` header unless the mail names one.
- [ ] The provider failing, the server failing, or a server without a `FromAddress`: retry and fail with the reason,
      never the host's server. The host's server is used only when the provider gives no SMTP server.
- [ ] One team's unreachable server is tried once per pass, so its queue does not hold up everybody else's mail.
- [ ] The mail log records the address used.
- [ ] `UserMail.TemplateHtml`: refused when queued without `{{content}}`; stored with the mail, and purged with a sensitive one.
- [ ] A preview of a mail in a given template, through the renderer that sends it.

## Finish

- [ ] Version 4.24 with its note in `build.yml`.
- [ ] `docs/articles/team-email.md`, `docs/articles/user-mail.md`, `Tharga.Team.Email/README.md`, and the sample.
- [ ] Package updates checked again.
- [ ] Clean build without warnings, full suite, user confirms, `plan/` archived and removed, pull request.

## Decisions (user, 2026-12-24)

1. Three pull requests, one per part. This branch carries part 1; parts 2 and 3 get a branch each, and the last one closes #674.
2. The connection test is a scope-checked, team-bound service: the team first, behind `mailbox:manage`. It makes the
   server connect to an address a user typed, so it is not open to everybody who can reach it.
3. With no `ConnectTeamServer` set, the built-in connector refuses addresses that are not public.

## Known limits, to state in the documentation

- Nothing is taken from the mail queue until the host's own SMTP is configured, so a host needs that for team mail too.
- `AddThargaTeamMailbox` still needs a `Domain`, with or without a catch-all.

## Last session

2026-12-24: part 1 implemented and documented. Next: the user tests it, then the pull request for part 1 ("Part of #674"), then
part 2 on a branch of its own.
