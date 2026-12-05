# Feature: dialogs say OK on ordinary confirmations, and keep the verb on destructive ones (#606)

## Goal

The convention decided on 2026-08-02: an ordinary confirmation says `OK`; a destructive one keeps its own verb, because
a generic label on something irreversible understates it. Cancel is already rightmost everywhere (3.11, PR #182).
Labels are text keys, so a host can override any of them; this changes the defaults.

## Scope

### A. Custom dialogs: `Save` becomes `OK` (the issue as filed)

- `UserNameDialog` step 1: uses its existing `team.userName.ok`, the key step 2 already uses.
- `UserEmailDialog`, `MemberRolesAndScopesDialog`: a new `…ok` key each, as `TeamDialog`, `AssignOwnerDialog` and
  `UserNameDialog` already have.
- The two API key edit dialogs, `SystemApiKeyScopesDialog` and the one `ApiKeyView` builds inline for a team's key:
  one new `team.apiKeys.ok`. (The survey took the inline one for a page; it is a dialog, so both uses of
  `team.apiKeys.save` change.)
- The `…save` keys no longer shown stay as fields (a host's translation code may reference them), documented as unused.
- Transfer ownership keeps `Transfer`: the owner gives the team away, and the button is already styled as a warning.

### B. `DialogService.Confirm` with no labels (found while surveying)

Thirteen confirmations pass no `ConfirmOptions`, so Radzen shows its own `Ok` / `Cancel`: English whatever the host's
language, not overridable, and `Ok` even on deleting a team. Each gets translatable labels:

- Destructive, a verb: delete team (`TeamActionsMenu`), delete API key (team and system), remove member, leave team,
  regenerate API key (team and system; the old key stops working).
- Ordinary, `OK`: lock API key (team and system), disable API key (team and system), suspend member, disable user.

### C. Left as they are

Confirmations that already name their action: `Send` (messages), `Send request`, `Approve` (grants access),
`Change address` (retires the old one), `Archive`, `Close it` (support case), `Start` (simulation), `Link` (identity),
`Delete` (user, teams list). Each says what happens rather than confirming a form.

### D. The guard

Extend the source-scanning dialog test:

- Nesting-aware matching of button rows (`shared-instructions.md` → *Dialogs and button order*); the current
  non-greedy regex stops at the first nested `</RadzenStack>`.
- Recognise a cancel labelled through a text key (`_text[….Cancel]`). Four hand-rolled cancels are invisible to the
  order check today.
- The label rule: a dialog's confirming button resolves (through its `TextKey`) to `OK` unless it is on a short list
  of named actions; every `DialogService.Confirm` passes its own labels.
- Self-checks for each, so a scan that matches nothing cannot pass.

## Not in scope

Swapping the hand-rolled cancels for the shared `CancelButton`; `Save` buttons on pages.

## Acceptance criteria

- The five `Save` dialogs say `OK` by default.
- No `DialogService.Confirm` falls back to Radzen's labels; the destructive ones name the action.
- The guard fails on a dialog that says `Save` or a `Confirm` with no labels, and passes on the current sources.
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #606 is closed through it.
