# Feature: pending invitations for a signed-in user

Issue: [Tharga/Team#642](https://github.com/Tharga/Team/issues/642). Branch: `feature/642-pending-invitations`.

## Goal

A signed-in user sees the invitations sent to their own email address without needing the link: a badge with
the count in the host's header, and a list on the invitation page to accept or decline from. Today the link is
the only way in, so a lost or filtered mail, or a host page that does not read the link, leaves the invitee
with no way to find an invitation the application could match to them.

## Decisions (2026-12-09)

- **Opt-in, and only for an address the sign-in provider verified.** `InvitationOptions` gets a function that
  takes the signed-in principal and returns its verified address, or null. Unset (the default) turns the
  feature off. The host chooses both the claim and the check, for example `email_verified == "true"` → the
  `email` claim. Nothing is matched unless it returns an address. Matching on an unverified or user-editable
  claim would let someone accept another person's invitation.
- **Abstract on the public interfaces, virtual in the store.** The new members on `ITeamInvitationService`
  and `ITeamService` have no default implementation, so a host decorator must forward them; they go under
  **Breaking for implementers** in the PR. The store lookup (`TeamServiceBase` protected member,
  `ITeamRepository`) returns nothing by default and is reported at startup when the feature is on, as the
  invite-key lookup is (Tharga/Team#286).
- **Scope:** service, store lookup with an index, the list in `TeamInviteView`, a `PendingInvitationsBadge`
  component, and an invitation-created hook. **Not** the built-in profile-menu item; the badge can be placed
  in a menu by the host.
- **Expired invitations are listed as expired, without Accept**, as a link to one is reported today; the badge
  counts open ones only.
- **The hook is told about every invitation created, with its team and address**, and the host decides
  whether the address belongs to one of its users. The toolkit has no service-level lookup of users by
  address to do that itself. The invite code is not passed: it is a bearer credential.

## Scope

1. `InvitationOptions.VerifiedEMail` (`Func<ClaimsPrincipal, string>`), null by default.
2. `ITeamInvitationService.GetInvitationsForCurrentUserAsync()` → `TeamInvitation[]`: the invitations for the
   caller's verified address (trimmed, case-insensitive), in live teams, excluding teams the caller has already
   joined. Each carries what `GetInvitationAsync` returns today (team key and name, address, status, invite
   key), never the roster. Empty when the option is unset, the caller is not signed in, or no address is
   verified. Answered through the existing `SetInvitationResponseAsync`, so accepting is audited as today.
3. `ITeamService.GetInvitationsByEmailAsync(email)` → the team and invite key of each outstanding invitation
   for that address (a new record), forwarded by the auditing and authorization decorators.
   `TeamServiceBase` implements it over a protected virtual that returns nothing by default;
   `TeamServiceCompleteness` reports it when the option is set.
4. `ITeamRepository.GetByInvitedEMailAsync(email)`, default returns nothing, implemented by `TeamRepository`
   over a new index on `Members.Invitation.EMail`; `InvitationRepositoryCheck` reports a replacement repository
   that lacks it when the option is set.
5. Blazor: `TeamInviteView` with no code lists the matched invitations, each with Accept and Decline;
   `PendingInvitationsBadge` shows an icon and the open count, links to `InvitePath`, and is hidden at zero.
   New text goes through text keys.
6. `ITeamInvitationObserver`, called by `TeamManagementService` after an invitation is created. An observer
   that throws is logged and never undoes the invitation.
7. Docs (README, `docs/articles`), and `MAJOR_MINOR` 4.17 → 4.18 with a note (4.17.0 is released).

## Acceptance criteria

- With the option unset nothing changes: no lookup runs, the list and badge show nothing.
- With it set, a signed-in user whose verified address matches an invitation sees it in the list and the
  badge, and can accept or decline it; accepting selects the team as following a link does.
- An unverified address (the function returns null) matches nothing.
- Address matching ignores case and surrounding spaces; deleted teams and teams already joined are left out.
- A custom store that lacks the lookup is reported at startup when the option is set, and not otherwise.
- The observer is called once per invitation created, and its failure never affects the invitation.
- Clean `--no-incremental` build with no warnings; full suite passes; test count read.

## Done when

All of the above hold, the docs describe the feature and its security condition, and the user has confirmed
the feature is done.
