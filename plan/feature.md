# Invitation codes only for those who may share them

Type: `fix`. Branch: `fix/invitation-key-exposure`. No public issue until it is released.

## Goal

An invitation's code is all it takes to join with everything the invitation gives. The team pages hand on a link only to a
caller who may share that invitation (Tharga/Team#673). The reads underneath do not make that distinction yet. They should.

## Scope

- `ITeamManagementService.GetTeamAsync`, `GetTeamByKeyAsync`, `GetMembersAsync`, `GetTeamMemberAsync`
- `ITeamDirectoryService.GetTeamsAsync` (both forms)
- `ITeamOversightService.GetAllTeamsAsync` (both forms)

In each, `Invitation.InviteKey` is null unless the caller may share that invitation: holds `member:manage` for that team now,
and is Owner or Administrator there or holds everything the invitation gives. One rule, the one the pages and
`ExtendInvitationAsync` use. The rest of the invitation (address, dates) stays.

## Not in scope

- `ITeamInvitationService`: the invitee's own path, checked by the code itself or a verified address.
- `ITeamService`, `ITeamRepository`: internal contracts, unchecked by design. The claims are built through them.
- `ITeamStateService`: hands components a plain `ITeam`, in the caller's own circuit.

## Acceptance criteria

- A caller with `team:read` only gets the members, without a code, from every read above. So does a holder of `teams:read`.
- A caller who may share an invitation gets its code from every read above, for the team they have selected.
- Below Administrator, only the codes of invitations giving no more than the caller holds.
- The stored member and the cached one are untouched: a copy is handed out.
- Copy link, extend and the link after inviting work as before for those who may.
- A host's member type of any shape: one whose invitation cannot be copied without its code is left out, and logged.

## Version

4.26. A host that reads the code with `team:read` alone now needs `member:manage`: "a grant now required for an existing
capability" is a minor by the rule in `build.yml`. No new public API.
