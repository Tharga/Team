# Plan: team-mail-sending (#674, part 3 of 3)

- [x] 1. Contracts: `UserMail.SendAsTeam` and `TemplateHtml`, `IUserMailOutbox.KeepsTeamSending` (default false, so an older outbox refuses), `IUserMailQueue.PreviewAsync` (abstract)
- [x] 2. `MailClient`: `sendTimeout` for the whole send, `MailSendResult.ServerFailed` (internal) tells a failed server from a refused mail, a team's failure is a warning
- [x] 3. The queue refuses: no team, an outbox that would lose the choice, a template without `{{content}}`, body and template together too long
- [x] 4. `TeamMailSending` and the dispatcher: policy first, then the team's server; never the host's after a failure; a failed server is remembered for the pass. The team's name is cleaned like the mail's, so a line break adds no header
- [x] 5. The template and the preview go through the one composer
- [x] 6. MongoDB outbox: the template is left out of pages, and a sensitive mail's is kept with its text and purged with it
- [x] 7. The sample: `ISampleTeamLetterService` (mailbox:manage) and "Write as the team" on the Team mail page, to the signed-in user only
- [x] 8. Docs (team-email.md, user-mail.md, both READMEs), version 4.25
- [~] 9. Full suite (10,781 per framework, 0 failed), clean build (0 warnings), 13 broken rules each caught by a test. Next: push for testing, then close out

## Last session
Built and verified. Not tried yet: a delivery through a real mail server with TLS, which the tests cannot do since a team's server must have an accepted certificate. The user tests that.
