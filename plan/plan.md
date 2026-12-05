# Plan: dialogs say OK on ordinary confirmations, and keep the verb on destructive ones (#606)

Branch: `feature/606-dialog-ok-labels` (from `master` at 34d289b1)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #601's close-out, master unchanged since).
- [ ] 2. Failing tests first: extend the dialog guard (nesting-aware rows, text-key cancels, the label rule, every
      `Confirm` passes labels) with self-checks. It should fail on the four `Save` dialogs and the thirteen bare
      `Confirm` calls.
- [ ] 3. A: the four dialogs to `OK` keys; old `…save` keys documented as unused.
- [ ] 4. B: labels for the thirteen `Confirm` calls, verbs for the destructive ones.
- [ ] 5. Render tests that pin a label where one exists (e.g. `UserEmailDialogRenderTests` overrides
      `UserEmailDialogText.Save`); docs check (text-key lists in the README or `docs/`).
- [ ] 6. Full test suite.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #606`.

## Notes

## README / docs changes needed

To be found in step 5: any list of text keys, and the release notes (the defaults change for every host that has not
overridden them).
