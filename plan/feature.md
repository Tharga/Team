# Feature: the team pages survive a caller with no resolved user (#605)

## Goal

`IUserService.GetCurrentUserAsync()` can return `null` for a signed-in principal, for example when a host's user
service refuses to resolve one that two stored users claim. The team pages then read `User.Key` and fail inside
their error boundary. A caller with no resolved user is a member of no team and is no member's "self"; every page
renders.

## Scope

- `TeamViewContext`: one check, "is this member key the caller's", that is false when there is no user or the key
  is empty. It reuses `MemberHighlight.IsCurrentMember`, which already has those semantics.
- Use it in every place that compares a member key with the caller's:
  - `TeamViewContext.IsMemberOf`, `HasAccessLevel` (the two the issue names)
  - `TeamViewContext.MyAccessLevel`, whose `User?.Key` matches a member whose `Key` is null when there is no user
  - `TeamMembersView`: the access level column (`Cannot change self or owner`), the two member-row guards and the
    member actions
  - `TeamActionsMenu.TransferOwnership`'s eligible members
- Not in scope: why the host's user service returns `null`. That is the host's decision; the toolkit's job is not to
  crash on it.

## Acceptance criteria

- `TeamComponent` in see-all-teams mode, with no resolved user, lists the teams and marks each "not a member"
  instead of failing.
- `TeamMembersView` with no resolved user lists the members, and no row is marked as the caller's.
- A member whose `Key` is null is never taken for the caller when there is no user (`MyAccessLevel`).
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #605 is closed through it.
