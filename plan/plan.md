# Plan: the order of AddThargaTeam and mcp.AddTeam() stops mattering (#608)

Branch: `feature/608-scope-order` (from `master` at 01f9cbdf)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked earlier today; nothing merged since changed
      packages).
- [x] 2. Check first (the issue's ask): one order dependency, `mcp:discover` registered by the host as a team scope.
      Put to the user with the cost of `o.Mcp`; they chose to fix the one case (2026-12-05).
- [x] 3. Tests: `ScopeDefaultRegistrationTests` (Service; seven: either order, grant-only over a default, two defaults,
      place kept, `Register` twice still refused, an override on a default) and two in `AddTeamTests` (the host
      registering `mcp:discover` before and after). Written first: the registry tests could not compile, and the
      after-order MCP test failed with "Scope 'mcp:discover' is already registered."
- [x] 4. `ScopeRegistry.RegisterDefault`: skipped when the name exists; otherwise kept by name, and `Add` replaces it
      in place instead of throwing. `mcp.AddTeam()` registers `mcp:discover` with it in place of its one-sided check.
- [x] 5. Docs: the MCP README (granting at another level; either order), and *The toolkit's own scopes* in the
      implementation guide. 48 Service, 330 MCP and 110 Blazor scope tests pass on net10.0 and net11.0.
- [~] 6. Full test suite.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #608`.

## Notes

## README / docs changes needed

The MCP section of `implementation-guide.md`; `ScopeRegistry` remarks.
