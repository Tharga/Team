# Plan: retired-scope-overrides (#661)

Branch: `fix/661-retired-scope-overrides`

## Steps

- [x] 1. `chore(deps): nuget update` (b3968b5). MailKit 5.1.1, MimeKit.Cryptography 5.1.1, AngleSharp 1.11.2,
      HtmlSanitizer 11.0.90, Anthropic 13.23.0. Not taken: Swashbuckle 11 and Serilog.AspNetCore 11 (holds
      with reasons in their `.csproj`), and every 11.x Microsoft package offered on net10.0 (net10.0 stays
      on 10.x). Clean build, no warnings; 20,774 tests passed on net10.0 and net11.0.
- [x] 2. Failing tests first. `GrantCeilingTests`: key roles, key overrides (remove / keep while adding /
      add unregistered), member level, member tenant roles, member overrides (remove / add unregistered), a
      below-Administrator caller still refused. `SystemApiKeyScopeCeilingTests`: keep a retired scope while
      adding, remove it, add an unregistered one. 13 tests; 9 failed before the fix. The 4 that already passed
      pin behaviour that must not change: removal when the rest is registered, and the refusal below Administrator.
- [x] 3. Fix: `GrantCeiling.EnsureOverridesRegistered` and `SystemGrantCeiling.EnsureRegistered` skip names the
      target already holds; `EnsureCanGrantAsync` / `EnsureCanGrant` take them as an optional last argument, and
      the six call sites pass the target's stored overrides or system scopes. Create and invite pass none.
- [x] 4. Clean build, no warnings; 20,800 tests passed on net10.0 and net11.0.
- [x] 5. Docs: `docs/articles/implementation-guide.md`. Grant table row now says "adding", with a paragraph on
      a retired override (since 4.23); the system-key table row says the same. READMEs do not describe the
      registration check, so they need no change.
- [~] 6. Records: #661 closes through the PR. Reword its public text (it names internal products) and
      comment the picker correction, after the user approves the exact text.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md` to the Plan directory `done/`, remove `plan/`,
      final commit `fix: retired-scope-overrides complete`, push, open the PR.

## Notes

- 2026-12-19: the issue says the picker hides retired names. It does not: `ScopeVisibility.Options` lists
  existing overrides. Key saves fail because `ApiKeyView` re-sends roles first. Recorded in `feature.md`.

## Last session
