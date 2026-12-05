# Plan: a notice that someone else's entry answers were forgotten costs a circuit nothing (#575)

Branch: `fix/575-entry-invalidation-user-key` (from `master` at 9d9f9aa8)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #606's close-out today, master has not
      changed packages since).
- [x] 2. Failing tests first: `EntryInvalidationLookupTests` (7), a provider with a counting user service and a real claim
      revalidator. Failed: ten notices for someone else made ten lookups, and eleven after a refresh. The own user's
      refresh, a new principal, a user not found or a failed lookup, and a signed-out circuit already behaved; those
      tests guard them.
- [x] 3. Fix: the provider remembers `KnownUser(principal, key)` and compares before any lookup. Tied to the principal by
      reference, so a circuit handed another principal looks up again and a remembered key never answers for someone
      else; a lookup that found nobody or threw is not remembered. `SetRefreshed` carries the key to a principal the
      library refreshed itself, on the notice path and in the interval loop. 142 provider, guard, notifier,
      eviction, session and transported-claims tests pass on net10.0 and net11.0.
- [x] 4. Docs: one sentence in the guide's *When the answer changes* bullet. No README change.
- [~] 5. Full test suite.
- [ ] 6. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #575`.

## Notes

## README / docs changes needed

None expected; to be confirmed in step 4.
