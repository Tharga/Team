# Feature: system roles, who holds them and not only what they grant (#607)

## Goal

`ConfigureSystemRoles` says what a system role grants, but not who holds it: every host that uses system roles builds a
store, an admin UI, an enricher and a way for a revoke to take effect. #607 asks for an optional assignment service
that does this, additive to the identity provider and the host's enricher. The user agreed the approach below
(2026-12-06).

## What the code shows

- System scopes are derived from the caller's `ClaimTypes.Role` claims by `ISystemRoleRegistry`
  (`TeamClaimsIssuer.AddSystemScopes`), on each HTTP request and when a transported principal is rebuilt (#595).
  Consent to a team is also resolved from those role claims.
- The circuit's revalidator keeps system scopes as they are and returns early when no team is selected, so a revoked
  role would stay until the next sign-in.
- `ITeamEntryNotifier` already makes a named person's circuits re-evaluate at once (#575), and a host relays it
  across instances.
- An API key with an owner resolves to its owner's user record (#547).
- System API keys already have a grant ceiling (#522); deleting a user already removes their personal system keys.

## Scope

- **Core (`Tharga.Team`):** `ISystemRoleAssignmentStore` (read a user's roles, list all, add, remove, remove a user's),
  `SystemRoleAssignment` record, `ISystemRoleAssignmentService` (list, assignable roles, assign, revoke; all
  `users:manage`). `ISystemRoleRegistry.RoleNames` (default empty), so the assignable roles are the defined ones.
- **Store (`Tharga.Team.MongoDB`):** one document per user and role, unique index on both, registered with `TryAdd`.
- **Service (`Tharga.Team.Service`):** the ceiling: a defined role only, and nothing the caller does not hold: every
  system scope the role grants, and, for a consent role, a consent role of their own. No exemption. Revoke needs the
  same as assign. An audit decorator records user and role. The person's circuits are told at once through
  `ITeamEntryNotifier`. Deleting a user removes their assignments.
- **Claims (`Tharga.Team.Blazor`):** an assignment adds the role claim, with a marker, after the host's enricher and
  before system scopes and consent are worked out. Not for an API key, not for a role the caller already holds, not
  for a role no longer defined. Transport leaves assigned roles out and the rebuild reads them again. The revalidator
  reads them again on each pass and on a notice, with or without a team selected, and removes only marked roles.
- **Switch:** `o.EnableSystemRoleAssignments` on `AddThargaTeam`. Off: nothing is read and behaviour is as today.
- **UI:** a *System roles* action on `UsersListView` opening a dialog to assign and revoke, and a badge per assigned
  role. Roles the caller cannot assign are shown disabled, with the reason.
- **Sample and docs:** the sample enables assignments; the enricher stays as the bootstrap for the first holder.
  Implementation guide, user management article, READMEs.

## Acceptance criteria

- With the switch on, an assigned role puts its system scopes and consent on the holder's claims without an enricher.
- A role from the identity provider or the enricher is never removed by a revoke; either source grants the role.
- A revoke takes effect at once on the person's circuits, and within the revalidation interval otherwise, whether or
  not a team is selected.
- A caller cannot assign or revoke a role that grants anything they do not hold.
- An API key never gains its owner's assigned roles.
- With the switch off, nothing changes. Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #607 is closed through it.
