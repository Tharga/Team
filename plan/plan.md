# Plan
- [x] Branch from master. No package updates: only the 11.x versions held back for net10.0
- [x] Failing tests
- [x] The takeover in `tab-team.js`, started by the initializer: `beforeWebStart` for a Blazor Web App, `beforeStart` for `blazor.server.js`
- [x] Implementation guide and the package README
- [x] Check in the sample with two teams. The focus event was sent by script, since the automation does not really switch tabs
- [x] Full tests, clean build, commit
- [ ] Review, then close: archive the plan, push, pull request

## Decisions
- A page that loads without focus takes nothing, so a window that reloads itself in the background does not take the cookie from the one in use.
- Local storage is left as the team chosen last. A new tab takes the cookie's team first, so the two may differ without a reload loop.
- No public call for claiming the cookie: it would not close the side-by-side case reliably.

## Last session
Done and checked. A patch release: no new public API. Next is the review.
