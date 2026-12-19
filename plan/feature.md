# Fix: a retired scope override blocks every edit of its key or member (#661)

## Goal

A key or member whose stored scope overrides still name a scope that is no longer registered can be edited
again: its roles, its level and its other overrides change as usual, and the retired name can be removed.
Granting a name that is not a registered scope stays refused.

## What is actually wrong (verified 2026-12-19 against `master` b2153c8)

`GrantCeiling.EnsureCanGrantAsync` starts with `EnsureOverridesRegistered(overrides)`, and five callers pass
overrides the edit does not add:

| Call | Passes | Effect on a target holding a retired name |
|---|---|---|
| `ApiKeyManagementService.SetRolesAsync` | the key's stored overrides | always refused |
| `ApiKeyManagementService.SetScopeOverridesAsync` | the full new list | refused unless every retired name is unticked |
| `AuthorizationTeamServiceDecorator.SetMemberRoleAsync` | the member's stored overrides | always refused |
| `AuthorizationTeamServiceDecorator.SetMemberTenantRolesAsync` | the member's stored overrides | always refused |
| `AuthorizationTeamServiceDecorator.SetMemberScopeOverridesAsync` | the full new list | refused unless every retired name is unticked |

**Correction to the issue text:** the picker *does* list a retired override, checked and removable
(`ScopeVisibility.Options` adds the existing overrides). Saving a key still always fails because the
`ApiKeyView` edit dialog re-sends the roles whenever roles are shown, and `SetRolesAsync` runs first.

## Scope

- `GrantCeiling` checks registration only for the names an edit **adds**: those not already among the
  target's stored overrides. Internal class; no public API changes.
- The five call sites above pass the target's stored overrides as the existing ones. Creating a key and
  inviting a member have no existing overrides, so everything they carry is checked, as today.
- **The same defect on system keys** (`SystemApiKeyManagementService.SetSystemKeyScopesAsync`, through
  `SystemGrantCeiling.EnsureCanGrant`): registration is checked on the whole new set, so a system key cannot
  keep a retired system scope while gaining a new one. Same fix: check registration for added names only.
  Found while auditing the sibling surface; included because it is the same rule.
- Docs: the "Granting is limited to what the granter holds" table in `docs/articles/implementation-guide.md`
  says an unregistered override is refused for everyone; it becomes "adding one", plus a line on a retired
  one already held.

## Decisions

- **The subset test is unchanged.** A caller below Owner or Administrator still cannot change a key or member
  holding a name they do not hold, retired or not. The ceiling cannot know that an unregistered name grants
  nothing (a host may check it with a policy of its own), so ignoring it would open a hole. Owners and
  Administrators, and overseers for keys, are exempt, so someone can always clean it up.
- **A retired name is kept, not dropped, on an edit that does not touch overrides.** Dropping it during a
  role or level change would be a second write the caller did not ask for.

## Out of scope (findings, to file separately if wanted)

- A retired override still composes into the holder's effective scopes and claims
  (`ScopeRegistry.GetEffectiveScopes` unions overrides unfiltered), so it becomes a real grant the day a scope
  by that name is registered again.
- The picker shows a retired name with no mark saying it is retired. Marking it needs a text key, which is new
  public API and a minor version.

## Acceptance criteria

- An Administrator can change the roles and the scope overrides of a key holding a retired override.
- An Administrator can change the level, the tenant roles and the scope overrides of a member holding one.
- Removing a retired override is allowed; keeping it while adding a registered scope is allowed.
- Adding a name that is not registered is still refused, for an Administrator too, and the message names only
  the added names.
- A caller below Administrator is still refused on a key holding a name they do not hold.
- A system key holding a retired system scope can gain a registered scope and can lose the retired one;
  adding an unregistered system scope is still refused.
- Full suite passes on net10.0 and net11.0; clean build has no warnings.

## Done condition

PR merged with `Closes #661`. Ships in **4.23.0**: `MAJOR_MINOR` is already 4.23 and unreleased (latest tag
4.22.0), and this change adds no public API.
