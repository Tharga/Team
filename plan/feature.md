# Feature: each browser tab keeps its own team, and a link can open a given team

Issue: Tharga/Team#652. Branch: `feature/652-team-per-tab`.

## Goal

Two tabs of one browser can work in two different teams. A tab keeps its team through a reload and a reconnect,
whatever another tab chose. A link can open a given team in the tab that follows it.

## Why

The selected team lives in the `selected_team_id` cookie, shared by every tab. A circuit carries its team on its
claims, but every new request a tab makes (reload, new tab, forced navigation, reconnect) takes the cookie's team.
A tab that reconnects after another tab switched is given the other team's claims while its selector still shows its
own team, and calls for its own team are refused until it is reloaded.

## Scope

- **One place answers which team a request carries** (`RequestTeam`): the team a tab sent on the Blazor connection
  (`/_blazor`, negotiate included) or on the session activity report, otherwise the cookie. Used by the claims
  transformation, the session activity endpoint and the session cookie check, which read the cookie themselves today.
- **The tab remembers its team** in `sessionStorage`. `TeamStateService` writes it whenever the selection settles or
  is chosen. The cookie and local storage stay, as the team a new tab starts in.
- **A JavaScript initializer** (`Tharga.Team.Blazor.lib.module.js`) adds the tab's team to the Blazor connection's
  address, for Blazor Web App (`beforeServerStart`) and `blazor.server.js` (`beforeStart`). No host markup changes.
  `session-activity.js` sends it with the activity report.
- **A link opens a team**: `ThargaBlazorOptions.TeamLinkParameter` (default `selectTeam`, empty turns links off).
  Read when the tab arrives, resolved through the same rules as a manual choice, removed from the address once it is
  applied. Every reload the team state makes goes to the address without it.
- Choosing a team still reloads the page.

## Not in scope

- Plain HTTP requests (controllers, downloads, statically rendered pages) and the first prerendered render still follow
  the cookie.
- The team in the URL path (parked in the issue, with its trigger).
- In-app links without a forced load: the link is read when the tab arrives.

## Acceptance criteria

- A request to the Blazor hub naming a team is given claims for that team, not the cookie's. Any other request with
  the parameter still follows the cookie.
- The tab's team is written to `sessionStorage` on resolution and on selection, never during prerender.
- A link with the parameter selects the named team (when visible and allowed), stores it for the tab and the cookie,
  and leaves the parameter out of the address. A link to a team that is not visible changes nothing but is removed.
  A link refused by the entry guard keeps the parameter, so the step-up's return applies it.
- With the option empty, the parameter is ignored.
- Two tabs on two teams in the sample keep their teams through a reload and a reconnect (checked in a browser).
- Full build without warnings, full test suite green on net10.0 and net11.0.
- Docs: implementation guide, Blazor README. Version 4.20 with a note in `build.yml`.

## Done when

The user has tested from the pushed branch and says it is done.
