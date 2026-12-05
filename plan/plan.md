# Plan: forget the team entry guard's answers for a whole team, or for everyone (#568)

Branch: `feature/568-invalidate-team-or-everyone` (from `master` at 6b182822)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #606's close-out today; neither #606 nor
      #575 changed packages).
- [~] 2. Failing tests first: the cache (team and everyone forget the right answers and announce the right notice; a
      blank team does nothing; relayed team and everyone notices forget the same) and the circuits (a team notice
      refreshes circuits in that team without a lookup and leaves others alone; everyone refreshes every signed-in
      circuit).
- [ ] 3. `ITeamEntryGuardState` methods, `TeamEntryInvalidatedEventArgs.UserKey` optional, `TeamEntryCache`.
- [ ] 4. The provider: team and everyone notices.
- [ ] 5. Docs: interface remarks and the guide.
- [ ] 6. Full test suite.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #568`.

## Notes

## README / docs changes needed

The guide's *When the answer changes* bullet and the relay advice under *Several instances*; README if it lists the
guard state's calls (it does not today).
