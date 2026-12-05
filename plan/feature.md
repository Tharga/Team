# Feature: the order of AddThargaTeam and mcp.AddTeam() stops mattering (#608)

## Goal

#608 asked for one options surface, so that the order of `AddThargaTeam` and `AddThargaMcp(mcp => mcp.AddTeam())`
cannot matter. Its "check first" found that only one thing still depends on that order, and the user chose to fix
that one case and keep the two calls (2026-12-05).

## What the check found

- **The one order dependency.** Both calls write into the same team scope registry when each runs, and
  `ScopeRegistry.Register` throws on a name already registered. The bridge registers `mcp:discover`, but skips it only
  when the name is already there. So a host that registers `mcp:discover` in `ConfigureScopes` itself (the workaround
  from #237) starts if `AddThargaTeam` runs first, with the host's level winning, and fails at startup with "Scope
  'mcp:discover' is already registered." if it runs second.
- **Everything else is order-free.** What the bridge reads from Team (consent options, the identity resolver, team
  context options, the services) is resolved when a request arrives. Role linking and scope overrides (#405) were
  made order-free earlier. The system scope registry skips a name already present.
- **Why no `o.Mcp`.** `AddThargaTeam` is in `Tharga.Team.Blazor`, which does not reference `Tharga.Team.Mcp` or
  `Tharga.Mcp`. An `o.Mcp` section would make every Blazor host pull in the MCP packages, and the host would still call
  `AddThargaMcp(...)` for the MCP builder that the bridge registers its tools and resources on.

## Scope

- `ScopeRegistry.RegisterDefault(name, level, description)`: a scope a module offers. A host's own `Register` of the
  same name replaces it, whether it runs before or after; a default for a name already registered is skipped. The
  replaced scope keeps its place in the catalogue. `Register` twice still throws.
- `mcp.AddTeam()` registers `mcp:discover` with it, in place of its one-sided check.
- Docs: the MCP section of the implementation guide; reply on #608 through the PR.

## Acceptance criteria

- A host registering `mcp:discover` as a team scope starts in either order, and its own registration wins in both.
- Two registrations of a name by `Register` still throw.
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #608 is closed through it with the explanation above.
