# Feature: forget the team entry guard's answers for a whole team, or for everyone (#568)

## Goal

`ITeamEntryGuardState.InvalidateAsync(userKey, teamKey)` forgets the guard's answers for one person. A host whose guard
answer depends on something that is not per person (a team's setting, such as "this organisation now requires BankID",
or a system-wide default every team inherits) has to loop over the members to apply a change at once, or cannot apply
it at all and waits for `TeamEntryOptions.CacheDuration` or the next revalidation. Two calls make it immediate:

```csharp
Task InvalidateTeamAsync(string teamKey, CancellationToken cancellationToken = default); // every user's answers in that team
Task InvalidateAllAsync(CancellationToken cancellationToken = default);                   // every answer
```

with the behaviour the per-person call has: the cached answers are forgotten, and every live circuit affected on this
instance re-evaluates at once.

## Scope

- `ITeamEntryGuardState` gains the two methods; `TeamEntryCache` implements them. A blank team key does nothing (it is
  never read as "everyone").
- **A notice can name a team, or everyone.** `TeamEntryInvalidatedEventArgs.UserKey` is no longer required: null with a
  team means everyone in that team, null with no team means everyone. A host's relay that copies `UserKey` and
  `TeamKey` as they are (the guide's example does) carries the new notices with no change; a new field would be lost
  by those relays. A blank but non-null user key is still ignored, as before.
- **The cache** forgets matching answers before anyone is told, for a relayed notice too, as today.
- **The circuits** (`TeamRevalidatingAuthenticationStateProvider`): a team notice refreshes the circuits working in
  that team, read from their own selected-team claim, with no user lookup; others ignore it. An everyone notice
  refreshes every signed-in circuit. The per-person path is unchanged (#575).
- Docs: the interfaces' remarks, the guide's *When the answer changes* bullet (including that an everyone notice
  costs one guard check per open circuit, and that a relay should accept notices only from the host's instances).

## Not in scope

- Badges for teams a circuit is not working in; they catch up on their own, as for the per-person call.
- The sample: renaming a team changes its guard answer for everyone, but the team-list event carries no team key and
  the team service is per circuit, so wiring it is more than a line.

## Acceptance criteria

- `InvalidateTeamAsync` forgets every user's answers in that team only, and announces a notice with no user and that
  team; `InvalidateAllAsync` forgets every answer and announces a notice with neither.
- A relayed team or everyone notice forgets the same answers on the receiving instance.
- Circuits in the team (or every circuit, for everyone) refresh their claims at once, with no user lookup; circuits in
  other teams and signed-out circuits do nothing.
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #568 is closed through it.
