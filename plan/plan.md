# Plan: the user menu's theme entry shows the current theme (#656)

## Steps

- [x] 1. Branch `feature/656-theme-entry-style` from master (with #658 merged), NuGet check.
  - Nothing to apply: only held packages are behind.
- [x] 2. One theme entry in `LoginDisplay`, and `TeamMenuText.DarkMode` removed, tests first (`LoginDisplayPreferenceTests`,
  `TextCatalogueAllTests`).
- [x] 3. Full build without warnings, full test suite on both targets.
  - 20,640 passed, none skipped; no warnings on a `--no-incremental` build.
- [x] 4. Docs: `implementation-guide.md`, `Tharga.Team.Blazor/README.md`, the sample's translation, the note in `build.yml`.
- [ ] 5. Close-out when the user says done: NuGet re-check, archive, `git rm -r plan`, final commit, PR `Closes #656`.

## Last session

2026-12-15: the user decided on the current-theme entry alone, without a switch or a setting.
Built, documented and green. Next: the user looks at the menu in the sample (it needs a sign-in), then step 5.
