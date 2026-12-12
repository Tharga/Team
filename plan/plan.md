# Plan: per-tab team and team links (#652)

## Steps

- [x] 1. File the issue (#652), branch `feature/652-team-per-tab` from master, NuGet check.
  - No updates to apply: every listed update is a held package with a recorded reason (Roslyn 4.8 in the analyzers,
    Serilog.AspNetCore in the sample, Swashbuckle on net10.0) or an 11.x Microsoft/System package on net10.0, which
    stays on the 10.x line. No newer 10.x versions exist.
- [~] 2. `RequestTeam`: the team a request carries, one place. Tests first. Use it in `TeamServerClaimsTransformation`,
  `SessionActivityEndpoint` and `SessionCookieEvents`.
- [ ] 3. Browser: `tab-team.js`, the `Tharga.Team.Blazor.lib.module.js` initializer, `session-activity.js` sends the tab
  team. Script tests.
- [ ] 4. `TeamStateService` remembers the tab's team in `sessionStorage` on resolution and on selection. Tests first.
- [ ] 5. Team link: `TeamLinkParameter` option, resolver preference, parameter removed from the address, reloads go to the
  address without it. Tests first.
- [ ] 6. Full build without warnings (`--no-incremental`), full test suite on both targets.
- [ ] 7. Verify in the sample app in a browser: two tabs, reload, reconnect, a link.
- [ ] 8. Docs: implementation guide, `Tharga.Team.Blazor/README.md`, 4.20 and its note in `build.yml`.
- [ ] 9. Push the branch for testing (after approval); close-out when the user says done.

## Notes

## Last session
