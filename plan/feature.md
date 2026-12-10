# Feature: operator path to add an existing user to a team (#645)

## Goal

An operator holding a system grant can make an existing account a member of any team, without an invitation, for
the cases the invitation route fails: a misspelled address, or a person who signed in some other way and has an
account but no team.

## Scope

- New system scope `SystemTeamScopes.AddMember` (`teams:add-member`), registered with the built-in system scopes.
- `AddMemberResult` (an `AddMemberOutcome` and whether an invitation was turned into the membership).
- `AddUserAsMemberAsync(teamKey, userKey, accessLevel, tenantRoles)` on `ITeamService` and `ITeamManagementService`,
  non-generic (target architecture rule 3: no generic methods).
- `TeamServiceBase` implements it; one store write through a new seam; `TeamServiceRepositoryBase` and
  `ITeamRepository` implement the conditional write for MongoDB.
- Authorization: the `teams:add-member` **and** `users:manage` system scopes, checked together up front. No in-team
  fallback, and an in-team claim of the same name does not count.
- Audit: one entry per call, the operator as actor, refusals included.
- Startup completeness check reports a host store that has not implemented the seam while the scope is grantable.
- UI: an "Add to team" action on each user's row in the Users view, shown to holders of both scopes.
- Docs, and the minor version raised to 4.19.

## Decisions

- **An open invitation for the same person becomes the membership** (decided 2026-12-10). A row keyed by the user
  that is not an active membership (invited or declined), or else an outstanding invitation to the user's email,
  is turned into the member row at the operator's level and roles, in one write. One row per person, and the old
  link stops working. Without this, accepting the old invitation later would add a second row with the same key
  (the Tharga/Team#641 symptom), because accepting does not check for an existing membership.
- **Both scopes, checked up front** (decided 2026-12-10). The operation reads the user by key, which is gated on
  `users:manage`. Checking both together gives one clear refusal instead of a hidden second requirement. The Users
  view already needs `users:manage`.
- **Non-generic**, unlike the issue's sketch: `TMember` is not needed, and generic methods work against rule 3.
- **Typed refusals**: deleted or missing team, unknown user, disabled user, already a member, `Owner` requested.
  A missing scope still throws `UnauthorizedAccessException`, as every gate does.
- **New interface members are abstract** (mission override): `ITeamService.AddUserAsMemberAsync`,
  `ITeamManagementService.AddUserAsMemberAsync`, `ITeamRepository.AddMemberUnlessPresentAsync`,
  `ITeamRepository.AcceptInvitationAsMemberAsync`. Listed under "Breaking for implementers".
- **Not here:** the general fix to `AddMemberAsync` racing (Tharga/Team#641). The conditional add written here is the
  write #641 proposes, so it gets cheaper afterwards.

## Acceptance criteria (from the issue)

- A caller holding the system scope adds an existing user to any team at Administrator, User or Viewer level, with
  tenant roles; the user sees the team on their next resolve.
- A team's own Administrator, without the system scope, is refused for another team, as today.
- Each refusal above is a typed result, not an exception.
- Audited once per add.

## Done when

All of the above is implemented and tested, the full suite passes on net10.0 and net11.0, a clean build has no
warnings, docs and the version line are updated, and the pull request closes #645.
