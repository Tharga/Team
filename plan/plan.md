# Plan: sign-out tells Entra whose session is leaving (#601)

Branch: `fix/601-logout-hint` (from `master` at 1e73ee42)

## Steps

- [x] 1. NuGet update: nothing new. Every package on offer is a documented hold (.NET 11 packages on net10.0, Roslyn
      4.8 for the analyzer, MailKit 5 #469, Serilog.AspNetCore in the sample, Swashbuckle 11 on net10.0); xunit.v3
      4.0.4 came in with #609.
- [ ] 2. Failing tests first: `SignOutHintTests` over the configured `OnRedirectToIdentityProviderForSignOut`, in the
      shape of `SessionEndedRedirectTests`. Claim present: `logout_hint` sent. No claim, or anonymous: not sent. A
      host's handler registered with `Configure` still runs, and a `logout_hint` it set is kept.
- [ ] 3. The post-configure in `AddThargaAuth`.
- [ ] 4. Docs: the optional claim under *Redirect URIs on the app registration*; the "Still here?" sign-out
      paragraph made accurate. README check.
- [ ] 5. Full test suite.
- [ ] 6. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #601`.

## Notes

## README / docs changes needed

`docs/articles/implementation-guide.md` (step 4).
