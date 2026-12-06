# Plan: neutral names in doc comments and test data (#623)

Branch: `chore/623-neutral-names` (from `master` at cec2fc86)

## Steps

- [~] 1. NuGet check.
- [x] 2. Reword the comments that name a reporter (nine shipped files, seven test files); map the names in test data
      onto `contoso` and `fabrikam`, case for case. One script, keeping each file's BOM and line endings. 31 files,
      195 lines; `git grep` finds none left.
- [ ] 3. Full suite.
- [ ] 4. Close-out: archive `feature.md`, remove `plan/`, push, PR with `Closes #623`.
