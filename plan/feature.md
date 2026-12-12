# Feature: read the active access simulation, and the caller without it, from a ClaimsPrincipal

Issue: Tharga/Team#651. Branch: `feature/651-simulation-from-principal`. Tier 2 in `mission.md` → *Priority*: a host
cannot work around it, since everything it needs is internal.

## Goal

A host enforcing access in its own services (REST, MCP, background work as well as components) can tell that a
request is simulated, and what is being simulated, from the `ClaimsPrincipal` alone. It can also get the caller as
they are without the simulation, to bound what the simulation may show.

## Why

`AccessSimulationState.GetActiveAsync()` reads the circuit's authentication state, so it serves components only.
`AccessSimulationCookie` and `AccessSimulationFilter.RestoreRemovedRoles` are internal. Access that is not a scope,
such as which records a member's tenant roles reach, is computed by the host from the member record, so under a
simulation the host shows the caller's own reach (or nothing, for a non-member) instead of the target's. The docs
("What it cannot reach") even tell hosts to call `AccessSimulationCookie.IsActive`, which they cannot.

## Scope

A public static class `AccessSimulationClaims` in `Tharga.Team.Blazor.Features.Simulation`, beside `AccessSimulation`:

- `AccessSimulation ActiveFor(ClaimsPrincipal principal, string teamKey)`: the simulation applied to that team, or
  null. Read from the marker claim through `AccessSimulationCookie.ReadForTeam`, the check both claims paths use. The
  marker is stamped only where the simulation was applied, so another team (or no team) gives null, as
  `ITeamGrantService` answers it. Returned as the cookie records it: level, roles and the scopes named beyond them.
- `ClaimsPrincipal WithoutSimulation(ClaimsPrincipal principal)`: the app roles the simulation removed put back, and
  the marker taken off. Team scopes, the access level and the team roles stay as issued under the simulation, and
  this is documented. The same instance when no simulation is on it.

`AccessSimulationState.GetActiveAsync` is unchanged.

## Not in scope

- Moving `AccessSimulation` to `Tharga.Team`. The whole simulation feature lives in `Tharga.Team.Blazor` today; a move
  is a separate decision (neutral to v4 either way).
- Issuing the caller's real team scopes again: that needs the store, and `ITeamGrantService` already answers other teams.

## Acceptance criteria

- `ActiveFor` returns the simulation for its own team; null for another team, no marker, a malformed marker, an empty
  team key or a null principal.
- `WithoutSimulation` restores every removed app role on every identity and removes the marker; leaves team scopes,
  access level and team roles alone; returns the same instance when nothing is simulated, and null for null.
- A principal narrowed by the real filter round-trips: `ActiveFor` finds it, `WithoutSimulation` brings the app role back.
- Docs: `access-simulation.md` (replaces the internal `AccessSimulationCookie.IsActive` snippet), Blazor README.
  Public API, so the minor version: 4.20 if it is still unreleased when the PR opens, else 4.21.
- Full build without warnings, full suite green on both targets.

## Done when

The user says it is done.
