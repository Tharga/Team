# Plan: the user menu's theme entry can show the current theme (#656)

## Steps

- [x] 1. Branch `feature/656-theme-entry-style` from master (with #658 merged), NuGet check.
  - Nothing to apply: only held packages are behind.
- [ ] 2. `ThemeEntryStyle`, `PreferenceOptions.ThemeEntry` and `LoginDisplay`, tests first
  (`LoginDisplayPreferenceTests`, `PreferenceWiringTests`).
- [ ] 3. Full build without warnings, full test suite on both targets.
- [ ] 4. Docs: `implementation-guide.md`, `README.md`, `Tharga.Team.Blazor/README.md`, the sample, the note in `build.yml`.
- [ ] 5. Close-out when the user says done: NuGet re-check, archive, `git rm -r plan`, final commit, PR `Closes #656`.

## Last session

Plan written 2026-12-15, waiting for the user to confirm it before any feature code.
