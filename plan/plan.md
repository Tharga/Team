# Plan: the order of AddThargaTeam and mcp.AddTeam() stops mattering (#608)

Branch: `feature/608-scope-order` (from `master` at 01f9cbdf)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked earlier today; nothing merged since changed
      packages).
- [x] 2. Check first (the issue's ask): one order dependency, `mcp:discover` registered by the host as a team scope.
      Put to the user with the cost of `o.Mcp`; they chose to fix the one case (2026-12-05).
- [~] 3. Failing tests: `ScopeRegistry` defaults (either order, two defaults, place kept, `Register` twice still
      refused) and `AddTeamTests` (the host registering `mcp:discover` after `mcp.AddTeam()`).
- [ ] 4. `ScopeRegistry.RegisterDefault`; `mcp.AddTeam()` uses it.
- [ ] 5. Docs.
- [ ] 6. Full test suite.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #608`.

## Notes

## README / docs changes needed

The MCP section of `implementation-guide.md`; `ScopeRegistry` remarks.
