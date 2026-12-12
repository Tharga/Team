# Plan: per-tab team and team links (#652)

## Steps

- [x] 1. File the issue (#652), branch `feature/652-team-per-tab` from master, NuGet check.
  - No updates to apply: every listed update is a held package with a recorded reason (Roslyn 4.8 in the analyzers,
    Serilog.AspNetCore in the sample, Swashbuckle on net10.0) or an 11.x Microsoft/System package on net10.0, which
    stays on the 10.x line. No newer 10.x versions exist.
- [x] 2. `RequestTeam`: the team a request carries, one place. Tests first. Use it in `TeamServerClaimsTransformation`,
  `SessionActivityEndpoint` and `SessionCookieEvents`.
  - The tab's name (`tharga-team`) is honoured only on `/_blazor` (any sub-path, so negotiate too) and the activity route.
    Any other request follows the cookie, so a crafted address elsewhere cannot pick a request's team. Exactly one
    non-empty value, or the cookie.
- [x] 3. Browser: `tab-team.js`, the `Tharga.Team.Blazor.lib.module.js` initializer, `session-activity.js` sends the tab
  team. Script tests.
  - The initializer wraps `configureSignalR`: runs the host's own first, then re-addresses `builder.url` with the team,
    read from session storage for every connection built. Checked in Node against a fake builder (no team, team, host
    configured, wrapped twice, read again). Hub at a custom path: the server does not recognise it, so it follows the
    cookie (documented).
- [x] 4. `TeamStateService` remembers the tab's team in `sessionStorage` on resolution and on selection. Tests first.
  - Written through `sessionStorage.setItem` by interop, on every settled resolution and on every choice (step-up and
    the invitation's no-reload selection included), always before a reload. Never during prerender, never for a refused team.
- [x] 5. Team link: `TeamLinkParameter` option, resolver preference, parameter removed from the address, reloads go to the
  address without it. Tests first.
  - `TeamSelectionResolver` gained an overload with the linked team first. The link is read on arrival only (the first
    resolution in a circuit). Applied: the reload goes to the address without it, or, with no reload needed, an
    in-circuit replace removes it. Refused by the guard: left in, so the step-up's return applies it. Every reload the
    team state makes goes to the address without a link; with none in the address it is still `Refresh(true)`.
- [x] 6. Full build without warnings (`--no-incremental`), full test suite on both targets.
  - 0 warnings. 20,532 tests passed on net10.0 and net11.0.
- [~] 7. Verify in the sample app in a browser: two tabs, reload, reconnect, a link.
- [ ] 8. Docs: implementation guide, `Tharga.Team.Blazor/README.md`, 4.20 and its note in `build.yml`.
- [ ] 9. Push the branch for testing (after approval); close-out when the user says done.

## Notes

## Last session
