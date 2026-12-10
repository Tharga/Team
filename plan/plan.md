# Plan: operator path to add an existing user to a team (#645)

Branch: `feature/645-operator-add-member` (from `master` at 4.18.0).

## Steps

- [x] 1. **Package updates up front.** `dotnet list package --outdated` lists only the 11.x line for the net10.0
      references (net11.0 already uses it, and net10.0 stays on 10.x), Swashbuckle 11 (held on net10.0, reason in
      `Tharga.Team.Service.csproj`), Serilog.AspNetCore 11 (held in the sample) and Microsoft.CodeAnalysis.CSharp 5
      (held at 4.8 in the analyzer). Nothing to apply.
- [x] 2. **Contracts.** `SystemTeamScopes.AddMember`, `AddMemberOutcome`, `AddMemberResult`,
      `ITeamService.AddUserAsMemberAsync`, `ITeamManagementService.AddUserAsMemberAsync` and the forwarding in
      `TeamManagementService`; register the system scope; add the member to every implementer and test fake.
      Non-generic. The three hand-written `ITeamService` stubs in the service tests got a `NotUsed` member.
- [x] 3. **Domain.** `TeamServiceBase.AddUserAsMemberAsync` and the seam `AddAcceptedTeamMemberAsync` (virtual,
      throws when not overridden). Order: Owner, team, user, membership. A row keyed by the user that is not an
      invitation counts as a membership, suspended or not. The invitation turned into the membership is a declined one
      keyed by the user first, else an open one to the user's address (trimmed, ignoring case); its invited name seeds
      the user's name, as accepting does. A refused write is explained by reading the team again. 22 tests in
      `AddUserAsMemberTests`.
- [x] 4. **Authorization.** Both system scopes checked together, one message naming both. 13 tests in
      `AddUserAsMemberAuthorizationTests`.
- [x] 5. **Audit.** Action `add-member`, target the user, metadata member key, level, roles and
      `member.frominvitation` (new `AuditMetadataKeys.MemberFromInvitation`). A refusal is an unsuccessful entry whose
      error is the outcome's name. 10 tests in `AddUserAsMemberAuditTests`.
- [x] 6. **MongoDB store.** `ITeamRepository.AddMemberUnlessPresentAsync` (a `$push` filtered on a live team with no
      row for the key) and `AcceptInvitationAsMemberAsync` (a positional `$set` of the invitation's row, filtered on the
      code and on no other row for the key; the driver renders both array conditions under one `Members` key). Both
      abstract. `TeamServiceRepositoryBase` builds a new row with the host's `CreateTeamMember` (level only) and sets
      the membership fields over it. No real-database tests exist in this repo, so rendered filters and updates are
      asserted, as for the owner guards: 5 in `TeamRepositoryDirectAddTests`, 3 in `DirectAddStoreTests`. The one
      hand-written `ITeamRepository` fake got the two members.
- [x] 7. **Completeness check.** Reported when a **system role maps** `teams:add-member`. Not on registration, since
      the toolkit registers the scope itself and every host on `TeamServiceBase` would be reported at every start.
      New `TeamServiceCompleteness.Find` overload with `addMemberReachable`. 4 tests in
      `AddMemberCompletenessCheckTests`, 1 in `TeamServiceCompletenessTests`.
- [x] 8. **UI.** `AddToTeamDialog` (team, level, roles; OK; refusals shown in place) opened from a new "Add to team"
      row action in `UsersListView`. Shown by `UserAdminGate.CanAddToTeam`: `teams:add-member`, `users:manage`,
      `teams:read` (the list of teams to choose from) and not for a disabled user. The roles a team offers moved from
      `TeamViewContext` to `Framework/TeamRoleOffer`, so the team page and the dialog offer the same ones. Text keys in
      `AddToTeamDialogText` and five new in `UsersListViewText`; the dialog is in `TextCoverageTests.Migrated`. The
      confirming button says OK, like the invite dialog. 13 bUnit tests, 4 for `TeamRoleOffer`, 5 gate cases.
- [~] 9. **Version.** `MAJOR_MINOR` 4.19 in `build.yml`, with the note.
- [ ] 10. **Docs.** `docs/articles/user-management.md` and the package READMEs.
- [ ] 11. **Verify and close out.** Clean build without warnings, full suite on both targets, `plan/` removed, PR.

## Notes

## Last session

2026-12-10: plan written, decisions recorded in `feature.md`. Next: step 2.

## README changes needed

- `Tharga.Team` README: the new system scope, if the README lists the system scopes.
