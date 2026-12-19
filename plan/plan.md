# Plan: retired-scope-overrides (#661)

Branch: `fix/661-retired-scope-overrides`

## Steps

- [x] 1. `chore(deps): nuget update` (b3968b5). MailKit 5.1.1, MimeKit.Cryptography 5.1.1, AngleSharp 1.11.2,
      HtmlSanitizer 11.0.90, Anthropic 13.23.0. Not taken: Swashbuckle 11 and Serilog.AspNetCore 11 (holds
      with reasons in their `.csproj`), and every 11.x Microsoft package offered on net10.0 (net10.0 stays
      on 10.x). Clean build, no warnings; 20,774 tests passed on net10.0 and net11.0.
- [ ] 2. Failing tests first. `GrantCeilingTests`: key roles, key overrides (remove / keep while adding /
      add unregistered), member level, member tenant roles, member overrides (remove / add unregistered), a
      below-Administrator caller still refused. `SystemApiKeyScopeCeilingTests`: keep a retired scope while
      adding, remove it, add an unregistered one.
- [ ] 3. Fix: `GrantCeiling` and `SystemGrantCeiling` check registration for added names only; pass the
      stored overrides or scopes from the call sites.
- [ ] 4. Full suite on both targets, clean build with no warnings.
- [ ] 5. Docs: `docs/articles/implementation-guide.md`, the grant-limit table and the system-key section.
- [ ] 6. Records: #661 closes through the PR. Reword its public text (it names internal products) and
      comment the picker correction, after the user approves the exact text.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md` to the Plan directory `done/`, remove `plan/`,
      final commit `fix: retired-scope-overrides complete`, push, open the PR.

## Notes

- 2026-12-19: the issue says the picker hides retired names. It does not: `ScopeVisibility.Options` lists
  existing overrides. Key saves fail because `ApiKeyView` re-sends roles first. Recorded in `feature.md`.

## Last session
