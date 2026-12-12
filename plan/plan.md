# Plan: AccessSimulationClaims (#651)

## Steps

- [x] 1. Branch `feature/651-simulation-from-principal` from master, NuGet check.
  - Nothing to apply, the same list as at #652's close-out: held packages with recorded reasons, and 11.x
    Microsoft/System packages that stay off net10.0.
- [~] 2. `AccessSimulationClaims.ActiveFor` and `WithoutSimulation`, tests first.
- [ ] 3. Full build without warnings, full test suite on both targets.
- [ ] 4. Docs: `access-simulation.md`, `Tharga.Team.Blazor/README.md`, the version note in `build.yml`.
- [ ] 5. Close-out when the user says done: NuGet re-check, archive, `git rm -r plan`, final commit, PR `Closes #651`.

## Notes

- Design from the code: the claims issuer stamps the `access_simulation` marker only when
  `AccessSimulationCookie.ReadForTeam(value, teamKey)` matches the team the claims are issued for, so reading it back
  with the same check gives "the simulation applied to that team" and agrees with `ITeamGrantService`.

## Last session
