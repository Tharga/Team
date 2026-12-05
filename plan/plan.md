# Plan: retire a team's previous mail address at once (#563, part 2)

Branch: `feature/563-retire-previous-address` (from `master` at c792f682)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked earlier today; nothing merged since changed
      packages).
- [~] 2. Failing tests first: the service (new primary, no secondary, the old key retired now, an older secondary too,
      a team with no key, the prefix kept), routing to the retired key, the MongoDB rotation with now, the view and
      dialog (unchecked rotates as before; checked shows the warning and retires at once; cancel does nothing).
- [ ] 3. Service method and contract.
- [ ] 4. `TeamMailRotateDialog`, the view, text keys.
- [ ] 5. Docs.
- [ ] 6. Full test suite.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #563`.

## Notes

## README / docs changes needed

`team-email.md` (*Rotating*, the scope table, the view).
