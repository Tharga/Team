# Plan: dialogs say OK on ordinary confirmations, and keep the verb on destructive ones (#606)

Branch: `feature/606-dialog-ok-labels` (from `master` at 34d289b1)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #601's close-out, master unchanged since).
- [x] 2. Failing tests first. `DialogMarkup` (new) is the shared scanner: rows paired by depth with nested stacks taken
      out, a cancel labelled through a text key counts, dialog footers told from page toolbars, `Confirm` calls with
      their arguments, labels resolved through their `TextKey` by reflection. `DialogButtonOrderTests` moved onto it
      and now checks dialog footers only (the users list's toolbar has a cancel in an `if` whose `else` holds the next
      button). `DialogLabelTests` (new): a footer's confirming button says `OK` unless on `NamedActions`; every
      `Confirm` passes a title, `OkButtonText` and `CancelButtonText`; self-checks. Failed on the five `Save` dialogs,
      the thirteen bare `Confirm`s and the approval's missing cancel label.
- [x] 3. A: five dialogs, not four. `ApiKeyView`'s "page" `Save` is the inline edit dialog for a team's key, so it and
      `SystemApiKeyScopesDialog` share a new `team.apiKeys.ok`; `team.userEmail.ok` and
      `team.component.editRolesAndScopesOk` are new; `UserNameDialog` uses its `team.userName.ok` on both steps. The
      `…save` keys stay declared and in `All` (a host's translation code may name them), documented as no longer shown.
- [x] 4. B: thirteen `Confirm`s get labels. Verbs: regenerate and delete API key (team and system), delete team, remove
      member, leave team. `OK`: lock and disable API key (team and system), suspend member, disable user. The three
      that passed no title (leave team, delete team, remove member) get one, so Radzen's English "Confirm" is gone too.
      The approval's confirm gets `team.accessRequest.cancel`. Long calls laid out one argument per line.
- [x] 5. `UserEmailDialogRenderTests` translates the new OK key; `MemberRolesAndScopesTests` finds the button by its
      key's default. Docs: *Dialog buttons* in `implementation-guide.md` under *Finding every key you can override*.
      1,556 dialog, label, catalogue and affected render tests pass on net10.0 and net11.0.
- [x] 6. Full test suite: 19,158 of 19,158 passed on net10.0 and net11.0 (the label scan adds a case per source file).
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #606`.

## Notes

## Last session (2026-12-05)

Steps 1-6 done and committed (`12e7c1c3`); not pushed. The user chose to include B and leave C as is. Next: push for
the user to try, or the step-7 close-out on their word. Release notes drafted in the session scratchpad. No PR yet.

## README / docs changes needed

To be found in step 5: any list of text keys, and the release notes (the defaults change for every host that has not
overridden them).
