# Feature: the message composer can open with a selection (Tharga/Team#636)

## Goal
A host that already knows whom it writes to, and in which category, hands that to `UserMessageComposeView`, so
staff do not pick dozens of teams again by hand.

## Parameters (read once, when the composer opens; everything stays editable)
- `InitialTeamKeys` (`IReadOnlyList<string>`): the teams chosen. "All teams" starts off (it already does).
- `InitialAccessLevels` (`IReadOnlyList<AccessLevel>`): who in them, by level, e.g. owners and administrators only.
- `InitialCategory` (`string`): the category chosen.

## Decisions
- **Teams without levels start with "everyone" on.** With "everyone" off and no level or role chosen, the chosen
  teams reach nobody (`UserMessageAudience`), so the preview would count zero and the use case ("tell those
  teams' users") would not work. Levels given means those levels only, "everyone" off.
- **What the composer does not offer is left out, never thrown on:** a team key not among the choices, a level not
  offered, a category staff may not write in (then the first category, as without the parameter). Duplicates are
  dropped. If nothing valid is left, it is as if the parameter was not given.
- The `Initial` prefix follows `TeamAccessRequestButton.InitialMessage`.
- New public API: a minor. 4.17 is not released yet, so it rides in 4.17 if merged before that is approved.

## Acceptance criteria
- Opening with `InitialTeamKeys` and `InitialCategory` shows those teams and that category chosen, and the preview
  counts that selection (read once on open).
- An unknown team key or a category staff may not write in is ignored rather than throwing.
- Without the parameters the composer behaves exactly as today.
- Changing a parameter after the composer opened does not overwrite what staff chose.

## Done when
The PR is merged.
