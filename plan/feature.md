# Feature: retire a team's previous mail address at once (#563, part 2)

## Goal

*Change address* rotates the key: the new one becomes primary, and the old one stays a secondary until
`RetirementPeriod` (90 days) has passed. A team whose old address leaked, or attracts spam, wants it gone straight
away. Part 1 (a team's own prefix) was PR #616; this PR closes #563.

## Scope

- **Service**: `ITeamMailboxService.RotateKeyRetiringPreviousAsync(teamKey)` under `mailbox:manage`, audited as a
  change. It makes a new primary as `RotateKeyAsync` does, but the current primary retires at once instead of staying
  as the secondary; an older secondary retires at once as before. A separate method, not a flag on `RotateKeyAsync`,
  because the audit log records the method and not its arguments: an immediate retirement shows as one. A team with
  no key gets its first, as with `RotateKeyAsync`.
- **Storage**: none new. The store's rotation already takes the moment the old primary retires; passing now retires
  it at once, in the same single write.
- **Mail to a key retired this way** follows the existing rule: it goes to the postmaster as retired, never dropped.
- **View**: *Change address* opens a dialog (`TeamMailRotateDialog`) in place of the plain confirmation: the same text
  and buttons, plus a choice to stop accepting the current address at once, with a warning that says plainly that
  senders still using it will no longer reach the team and their mail goes to the postmaster.
- Docs: `team-email.md` (*Rotating*, the scope table, the view).

## Not in scope

- Retiring a previous address without making a new one (a secondary from an earlier rotation). Possible follow-up.

## Acceptance criteria

- After `RotateKeyRetiringPreviousAsync` the team has a new primary and no secondary; mail to the old key goes to the
  postmaster as retired.
- The audit records the immediate retirement as its own method under `mailbox:manage`.
- The dialog offers the choice and its warning; unchecked it rotates as before, checked it retires at once.
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #563 is closed through it.
