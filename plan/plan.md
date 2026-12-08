# Plan: the message composer can open with a selection (Tharga/Team#636)

## Branches
- Team: `feature/636-compose-initial-selection`

## Steps
- [x] 1. NuGet update check: nothing to apply within a major; only the recorded holds are behind. No deps commit.
- [x] 2. Tests first: 6 in `UserMessageComposeViewRenderTests`. With the parameters declared but unused, the 4 that need the handover failed; "nothing valid" and "read once" passed, as they match today.
- [x] 3. `InitialTeamKeys`, `InitialAccessLevels`, `InitialCategory`, applied once in `OnInitializedAsync` (`ApplyInitialSelection`), then the list is read. All 29 composer tests pass.
- [x] 4. Full suite: 19,738 passed. Clean build: one intermittent BL0013 in `AccessSimulationState.cs`, not touched here and already on master: the analyzer reports once per type at one of six calls, only one of them suppressed. Two more clean builds showed none. Raised with the user, not fixed here.
- [x] 5. Docs: the parameters in docs/articles/user-messages.md (New in 4.17); the 4.17 note in build.yml names them.
- [~] 6. Push for review; close-out on the user's word
