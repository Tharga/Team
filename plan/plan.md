# Plan: a clean build without the intermittent BL0013 (Tharga/Team#639)

## Branches
- Team: `fix/639-access-simulation-bl0013`

## Steps
- [x] 1. NuGet update check: nothing to apply within a major; only the recorded holds are behind. No deps commit.
- [x] 2. `PrincipalAsync` in `AccessSimulationState`: the one call and the one suppression; the six methods use it.
- [x] 3. Four clean builds of Tharga.Team.Blazor in a row: 0 warnings each (before, one in three showed it). A clean solution build: 0 warnings, 0 errors. A scan found no other file mixing suppressed and unsuppressed auth-state reads. Full suite: 19,726 passed.
- [~] 4. Push for review; close-out on the user's word

## Notes
- No test to write first: the change removes a warning and keeps behaviour; the existing simulation tests cover the six methods. A build that is clean only sometimes cannot be pinned by a unit test; repeated clean builds are the check.
