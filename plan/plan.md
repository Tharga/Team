# Plan: a notice mail can be turned off from the mail itself (#626)

Branch: `feature/626-notice-opt-out` (from `master` at cec2fc86, tag 4.15.3)

## Steps

- [x] 1. NuGet update: `dotnet list package --outdated` on the solution shows only the documented holds (11.x on
      `net10.0`, including Microsoft.Extensions.AI; `Microsoft.CodeAnalysis.CSharp` 5; MailKit 5 under #469;
      Serilog.AspNetCore and Swashbuckle 11 on `net10.0`), so nothing to commit. Baseline: Release build clean
      apart from the 18 warnings of #625; 9,788 tests per target, none failed, on `net10.0` and `net11.0`.
- [x] 2. Token: a notice unsubscribe token under a Data Protection purpose of its own, one user and one notice,
      versioned like the category token. Tests first: round trip, altered, other version, and that a notice token
      and a category or contact token are never read as each other.
- [x] 3. Turning it off: an internal path that sets one notice off for one user on the token's authority, through
      the same defaults and deviation as `UserNoticePreferenceService.SetChoiceAsync`, audited as an unsubscribe;
      refused for a required or unknown notice. Tests first.
- [~] 4. Endpoint: the unsubscribe path answers a notice token too, a page that asks on GET, the change on POST
      and on one-click POST, the "turn it back on" line pointing at the notice settings. Tests first.
- [ ] 5. The mail: carry the notice keys with a queued notice mail; for one notice that can be turned off, the
      footer and the `List-Unsubscribe` headers in place of the category's (which a required category never
      had); for the summary, a link under each heading and the footer, no header; a preview with a link that
      turns off nothing. Tests first, through the dispatcher and the notice composer.
- [ ] 6. Texts: new keys for the footer, the summary's links and the page, with their English defaults, in the
      text catalogue the host translates.
- [ ] 7. Docs: `docs/articles/user-notices.md` (what a notice mail carries), the email README, the sample if it
      shows notice mail.
- [ ] 8. Full suite on both targets.
- [ ] 9. Close-out: NuGet re-check, archive `feature.md` to the plan directory, remove `plan/`, push, PR with
      `Closes #626`.

## Notes

## README / docs changes needed

`docs/articles/user-notices.md` (the paragraph saying the unsubscribe link comes only with an optional
category), `Tharga.Team.Email/README.md`.
