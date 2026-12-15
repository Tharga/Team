# Plan: a mail category with its own sender (#657)

## Steps

- [x] 1. Branch `feature/657-category-sender` from master, NuGet update.
  - `Anthropic` 13.20.0 to 13.21.0, the only update within the holds. Not taken: `Microsoft.CodeAnalysis.CSharp` (held
    at 4.8.0), Swashbuckle 11 on net10.0, Serilog.AspNetCore 11 in the sample, 11.x Microsoft/System packages on net10.0.
  - Full suite: 20,570 passed on net10.0 and net11.0, no warnings.
- [ ] 2. `UserMailCategory.FromAddress`, `FromName`, `ReplyTo`, and the registration checks, tests first
  (`UserMailCategoryTests`).
- [ ] 3. One shared rule for the sender, used by `UserMailDispatcher` and by the preview in `UserMessageService`, tests
  first: each fallback on its own, the mail's own values winning, the log, a notice, a mail to an address alone, the
  unsubscribe headers, and the preview equal to the sent mail.
- [ ] 4. Full build without warnings, full test suite on both targets.
- [ ] 5. Docs: `user-mail.md` (categories, the sender, bounces), `user-messages.md` (preview), `Tharga.Team.Email/README.md`,
  the sample, and `MAJOR_MINOR` 4.21 with its note in `build.yml`.
- [ ] 6. Close-out when the user says done: NuGet re-check, archive, `git rm -r plan`, final commit, PR `Closes #657`.

## Last session

Plan written 2026-12-15, waiting for the user to confirm it before any feature code.
