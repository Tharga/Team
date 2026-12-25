# Sending a team's mail through its own server, in its own look (#674, part 3 of 3)

## Goal
Mail that is a team's own correspondence goes out through the team's own SMTP server, from the team's address and in the team's own
frame. It is never sent from the host instead because the team's server failed. With nothing marked `SendAsTeam`, nothing changes.

## Scope
- `UserMail.SendAsTeam` and `UserMail.TemplateHtml`, kept by the MongoDB outbox. `IUserMailOutbox.KeepsTeamSending` declares it.
- The dispatcher: policy first, then the team's server from `ITeamMailServerProvider`.
- `TeamMailServerOptions.SendTimeout`.
- `IUserMailQueue.PreviewAsync`: a mail as its recipient would receive it, through the renderer that sends it.
- The sample: send a mail as the team from the "Team mail" page.

## Not in scope
OAuth2, a Sent folder, `SendAsTeam` on a batch or on contact mail, bounces that arrive in the team's own mailbox, views.

## Acceptance criteria
- With no provider registered, or no mail marked, every existing test and behaviour is unchanged.
- Mail for a team whose SMTP server is down is retried, then fails with the reason, and is never sent from the host's address.
- A refused address is never connected to. A server that does not offer TLS is refused before the password is sent.
- One team's unreachable server is tried once per pass.
- The non-production redirect applies to a team's server too.
- The mail log records the address used.

## Done condition
Full suite green on both frameworks, clean build without warnings, docs updated, the user has tested. The pull request closes #674.
