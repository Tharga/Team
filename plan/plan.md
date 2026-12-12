# Plan: AccessSimulationClaims (#651)

## Steps

- [x] 1. Branch `feature/651-simulation-from-principal` from master, NuGet check.
  - Nothing to apply, the same list as at #652's close-out: held packages with recorded reasons, and 11.x
    Microsoft/System packages that stay off net10.0.
- [x] 2. `AccessSimulationClaims.ActiveFor` and `WithoutSimulation`, tests first.
  - `ActiveFor` also requires the principal's selected team to be the team asked about, so a simulation is reported
    only where the issuer applied it. 17 unit tests, plus one through the real HTTP transformation
    (`AccessSimulationReachesBothPathsTests`).
  - `SimulationConsentReissueTests` guards that the removed-role record is read in the filter only. `WithoutSimulation`
    tells "nothing removed" from `RestoreRemovedRoles` returning the same instance instead of reading the record. The
    guard's remark and `RestoreRemovedRoles`' docs now name the second, documented consumer.
- [x] 3. Full build without warnings, full test suite on both targets.
  - 0 warnings. 20,570 passed.
- [~] 4. Docs: `access-simulation.md`, `Tharga.Team.Blazor/README.md`, the version note in `build.yml`.
- [ ] 5. Close-out when the user says done: NuGet re-check, archive, `git rm -r plan`, final commit, PR `Closes #651`.

## Notes

- Design from the code: the claims issuer stamps the `access_simulation` marker only when
  `AccessSimulationCookie.ReadForTeam(value, teamKey)` matches the team the claims are issued for, so reading it back
  with the same check gives "the simulation applied to that team" and agrees with `ITeamGrantService`.

## Last session
