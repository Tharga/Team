# Plan: forget the team entry guard's answers for a whole team, or for everyone (#568)

Branch: `feature/568-invalidate-team-or-everyone` (from `master` at 6b182822)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #606's close-out today; neither #606 nor
      #575 changed packages).
- [x] 2. Failing tests first: `TeamEntryWideInvalidationTests` (13: team and everyone forget the right answers and
      announce the right notice, a blank team does nothing, relayed team and everyone notices forget the same and are
      passed on, a blank user is still ignored, the per-person call unchanged) and four circuit tests in
      `EntryInvalidationLookupTests` (a team notice refreshes a circuit in that team with no lookup and leaves another
      team alone; everyone refreshes a signed-in circuit with no lookup; a signed-out circuit ignores both). They
      failed to compile on the two missing methods.
- [x] 3. `ITeamEntryGuardState.InvalidateTeamAsync` / `InvalidateAllAsync`; `TeamEntryInvalidatedEventArgs.UserKey` no
      longer `required` (null names everyone, in the team when one is set); `TeamEntryCache.Notify` ignores a set but
      blank user key, and a notice with no user and a blank team, so neither is read as everyone. `Forget` takes a null
      user as everyone.
- [x] 4. The provider: a notice with no user is decided from the circuit's selected-team claim (`Constants.TeamKeyCookie`,
      the one `TeamClaimRevalidator` refreshes), with no lookup. 159 entry, notifier, revalidation and eviction tests
      pass on net10.0 and net11.0.
- [x] 5. Docs: remarks on `ITeamEntryGuardState` (pick the narrowest call), `ITeamEntryNotifier` (accept only your own
      instances' notices), `TeamEntryInvalidatedEventArgs` (what a notice names). Guide: *When the answer changes*
      lists the three calls; *Several instances* says to copy both keys as they are and accept only your instances'
      notices. No README change.
- [~] 6. Full test suite.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #568`.

## Notes

## README / docs changes needed

The guide's *When the answer changes* bullet and the relay advice under *Several instances*; README if it lists the
guard state's calls (it does not today).
