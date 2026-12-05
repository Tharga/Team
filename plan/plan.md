# Plan: sign-out tells Entra whose session is leaving (#601)

Branch: `fix/601-logout-hint` (from `master` at 1e73ee42)

## Steps

- [x] 1. NuGet update: nothing new. Every package on offer is a documented hold (.NET 11 packages on net10.0, Roslyn
      4.8 for the analyzer, MailKit 5 #469, Serilog.AspNetCore in the sample, Swashbuckle 11 on net10.0); xunit.v3
      4.0.4 came in with #609.
- [x] 2. Failing tests first: `SignOutHintTests` (7) over the configured `OnRedirectToIdentityProviderForSignOut`, in
      the shape of `SessionEndedRedirectTests`. Claim present: `logout_hint` sent. No claim, an empty one, or nobody
      signed in: not sent. A host's handler registered with `Configure` still runs, a `logout_hint` it set is kept, and
      a response it handled is left alone. The two that expect the hint failed; Microsoft.Identity.Web's own sign-out
      handler runs in the test host without trouble.
- [x] 3. `AddThargaAuth` post-configures the OpenID Connect options: the handler already there runs first, then
      `AddLogoutHint` sets `logout_hint` from the `login_hint` claim unless the response is handled or a hint is set.
      130 auth and session tests pass on net10.0 and net11.0. Commit `2d900926`.
- [x] 4. Docs: `implementation-guide.md` gains *The `login_hint` optional claim (Entra)* under the redirect URIs, and
      the "Still here?" sign-out paragraph now says the provider is told only with that claim. The
      `Tharga.Team.Blazor` README's Authentication line mentions it, with no version (the next one is not known yet).
- [x] 5. Full test suite: 18,086 of 18,086 passed on net10.0 and net11.0.
- [ ] 6. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #601`.

## Notes

## Last session (2026-12-05)

Steps 1-5 done and committed (`2d900926` fix, tests and docs); not pushed yet. Next: push for the user to test against
an Entra tenant with the `login_hint` optional claim, or go straight to the step-6 close-out on their word. No PR yet.

## README / docs changes needed

`docs/articles/implementation-guide.md` (step 4).
