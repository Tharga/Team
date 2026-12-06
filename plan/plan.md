# Plan: system roles, who holds them and not only what they grant (#607)

Branch: `feature/607-system-role-assignments` (from `master` at 07b96407)

## Steps

- [x] 1. NuGet update: `dotnet outdated` on the solution shows only the documented holds (11.x on `net10.0`,
      `Microsoft.CodeAnalysis.CSharp`, MailKit 5 under #469, Serilog.AspNetCore and Swashbuckle 11 on `net10.0`).
- [x] 2. Core and store: `ISystemRoleAssignmentStore`, `SystemRoleAssignment`, `ISystemRoleRegistry.RoleNames` (default
      empty), the MongoDB store and collection (`SystemRoleAssignment`, unique on user and role, `TryAdd`). Tests first:
      `SystemRoleAssignmentStoreTests` (13).
- [x] 3. Service: `ISystemRoleAssignmentService` with the ceiling (every scope the role grants and, for a consent role,
      that role itself; no exemption, `apikeys:system:oversee` included; revoke needs the same; a role no longer defined
      can still be revoked), the audit decorator (user and role, refused calls too), `AddThargaSystemRoleAssignments`
      behind `o.EnableSystemRoleAssignments`, the notice through `ITeamEntryNotifier`, and removal on user delete.
      Tests first: `SystemRoleAssignmentServiceTests` (21).
- [x] 4. Claims: `AssignedSystemRoles` adds the role and a marker after the enricher (not for an API key, a role held
      already, or one no longer defined); on only when the service is registered. Transport leaves them out and the
      rebuild reads them again. The revalidator reads them again with or without a team, the system scopes follow the
      roles, and the team claims are built from the roles as they now are. A startup check refuses the switch without
      a store. Tests first: `SystemRoleAssignmentClaimsTests` (20). The existing claims tests (360) pass.
      Found by the tests: the refresh asked "held already?" of the old principal, so an assigned role never came back.
- [x] 5. UI: a *System roles* row action and a badge per assigned role on `UsersListView`, offered only when the
      service is registered and the caller holds `users:manage`; `SystemRolesDialog` lists every defined role with what
      it grants, disables the ones the caller may not change and says what they lack, shows a role no longer defined so
      it can be removed, and applies the changes on OK (a refusal stays open with the reason). Tests first:
      `SystemRolesDialogRenderTests` (7), `UsersListViewSystemRolesTests` (3). The dialog is tracked as migrated text;
      the service is on the injection guard's exclusion list, since only the list opens the dialog.
- [x] 6. Sample and docs: the sample switches assignments on (the enricher stays as the first Developer); the
      implementation guide (*Who holds a system role*, and the personal system key note), `user-management.md` (the
      scope table and *Assigning system roles*), and the Team, Blazor and MongoDB READMEs.
- [~] 7. Full suite.
- [ ] 8. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #607`.

## Notes

- Also fixed: two XML doc warnings from #620 (the AI factories' constructor parameters).

## README / docs changes needed

Implementation guide (system roles), `docs/articles/user-management.md`, `Tharga.Team/README.md`,
`Tharga.Team.Blazor/README.md`, `Tharga.Team.MongoDB/README.md` (collection name).
