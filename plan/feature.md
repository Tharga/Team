# Reading a team's own mailbox (#674, part 2 of 3)

## Goal
A team can run its own mailbox on any IMAP server, and the team mailbox reads it beside the catch-all. The host says which
teams have one and holds the credentials. With no provider registered, nothing changes for an existing host.

## Scope
- `ITeamMailServerProvider` and `TeamMailServer`: the host contract. It carries credentials, so nothing first-level injects it.
- `AddThargaTeamMailServers<TProvider>()`, and its options for the interval, the number read at once and the time for each.
- `ITeamMailServerStateStore` with a MongoDB implementation: position and last read per team and mailbox.
- `MailRouteReason.OwnMailbox`; the mail id includes the team.
- `ITeamMailServerService.GetReadStatusAsync`.
- Removing a team removes its positions and status.

## Not in scope
Sending and the mail frame (part 3), OAuth2, a Sent folder, views.

## Acceptance criteria
- With no provider registered, every existing test and behaviour is unchanged.
- Two teams with their own mailboxes and one on the catch-all each see only their own mail.
- A mailbox whose password stops working is `SignInRefused`, backs off, and the others are read as usual.
- A refused address is never connected to.
- A slow mailbox delays only itself.
- A mailbox disconnected or changed by the host is picked up on the next poll, also without a catch-all.
- Only mail the server received after `ReadSince` is taken.

## Done condition
Full suite green on both frameworks, clean build without warnings, docs updated, the user has tested.
