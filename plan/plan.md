# Plan: system roles, who holds them and not only what they grant (#607)

Branch: `feature/607-system-role-assignments` (from `master` at 07b96407)

## Steps

- [x] 1. NuGet update: `dotnet outdated` on the solution shows only the documented holds (11.x on `net10.0`,
      `Microsoft.CodeAnalysis.CSharp`, MailKit 5 under #469, Serilog.AspNetCore and Swashbuckle 11 on `net10.0`).
- [~] 2. Core and store: `ISystemRoleAssignmentStore`, `SystemRoleAssignment`, `ISystemRoleRegistry.RoleNames`, the
      MongoDB store and collection. Tests first.
- [ ] 3. Service: `ISystemRoleAssignmentService` with the ceiling, the audit decorator, registration behind
      `o.EnableSystemRoleAssignments`, the notice to the person's circuits, and removal on user delete. Tests first.
- [ ] 4. Claims: the assigned role and its marker on an HTTP request, the transport and rebuild, the revalidator with
      and without a team. Tests first.
- [ ] 5. UI: the *System roles* action, dialog and badges on `UsersListView`. Tests first.
- [ ] 6. Sample and docs.
- [ ] 7. Full suite.
- [ ] 8. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #607`.

## Notes

## README / docs changes needed

Implementation guide (system roles), `docs/articles/user-management.md`, `Tharga.Team/README.md`,
`Tharga.Team.Blazor/README.md`, `Tharga.Team.MongoDB/README.md` (collection name).
