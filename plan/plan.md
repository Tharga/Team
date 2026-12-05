# Plan: a notice that someone else's entry answers were forgotten costs a circuit nothing (#575)

Branch: `fix/575-entry-invalidation-user-key` (from `master` at 9d9f9aa8)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #606's close-out today, master has not
      changed packages since).
- [~] 2. Failing tests first: a provider with a counting user service; notices for others after the first make no
      lookup; the own user's notice refreshes and keeps the key; a new principal and a user not found are looked up
      again; a signed-out circuit looks nobody up.
- [ ] 3. Fix: remember `(principal, user key)` in the provider; compare before any lookup; carry the key over when
      the library sets a refreshed principal.
- [ ] 4. Docs: the `ITeamEntryNotifier` remarks or the guide, if they describe the cost.
- [ ] 5. Full test suite.
- [ ] 6. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #575`.

## Notes

## README / docs changes needed

None expected; to be confirmed in step 4.
