# Plan: two tests that fail under full-suite load (#618, #619)

Branch: `fix/618-619-flaky-tests` (from `master` at c792f682)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked earlier today; nothing merged since changed
      packages).
- [x] 2. Find the causes (see `feature.md`): a wall-clock deadline in the AI factories; bUnit's one-second default
      wait against a cold first load. Both reproduced.
- [~] 3. #619: the Blazor test assembly's default wait to 10 s; check with six copies at once.
- [ ] 4. #618: failing tests first (a manual clock; the too-slow answer), then a `TimeProvider` in both factories and
      their registrations.
- [ ] 5. Full test suite.
- [ ] 6. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #618`, `Closes #619`,
      and a comment on #619 correcting its "7 s when it passes".

## Notes

## README / docs changes needed

None: test-only for #619; for #618 an optional constructor parameter on internal factories.
