# Plan: pending invitations for a signed-in user

Feature scope in `plan/feature.md`. Issue: [Tharga/Team#642](https://github.com/Tharga/Team/issues/642).

## Package updates first

`dotnet outdated` on 2026-12-09, within the current majors:

| Package | From | To | Project |
|---|---|---|---|
| `MailKit`, `MimeKit.Cryptography` | 5.0.0 | 5.1.0 | `Tharga.Team.Email` |
| `HtmlSanitizer` | 11.0.75 | 11.0.88 | `Tharga.Team.Service` |
| `Anthropic` | 13.18.0 | 13.19.0 | `Tharga.Team.Support.Anthropic` |

Not taken, each held on purpose: Microsoft.* 11.x on `net10.0` (the 10.x line stays on `net10.0`),
`Microsoft.CodeAnalysis.CSharp` 4.8.0 (the oldest compiler the supported SDKs ship), `Swashbuckle.AspNetCore`
10.3.1 on `net10.0` and `Serilog.AspNetCore` 10.0.0 in the sample (both noted in their `.csproj`).

## Steps

- [x] **1. Package updates.** Commit `660719ea`. Clean `--no-incremental` build, 0 warnings from the code (one
  NuGet credential-provider warning from the environment); full suite 19,738 passed, 0 failed.
- [x] **2. Option and contracts.** `InvitationOptions.VerifiedEMail`; `TeamInvitationKey` record;
  `ITeamService.GetInvitationsByEmailAsync`; `ITeamInvitationService.GetInvitationsForCurrentUserAsync`;
  `ITeamInvitationObserver` with a `TeamInvitationCreated` record. Forward the new `ITeamService` member in
  `AuditingTeamServiceDecorator` and `AuthorizationTeamServiceDecorator`, and the invitation member in
  `ThrottledTeamInvitationService`; update the test fakes that implement either interface.
  Done: `VerifiedEMail` is `Func<ClaimsPrincipal, string>`; both interface members abstract; four test fakes updated.
- [x] **3. Service, tests first.** `TeamManagementService.GetInvitationsForCurrentUserAsync`: off when the option
  is unset, nothing without a verified address, matches trimmed and case-insensitive, leaves out teams already
  joined, reports expiry through `InvitationPolicy`, builds each `TeamInvitation` with the same code as
  `GetInvitationAsync` (shared, not copied).
  Done: `InvitationsForCurrentUserTests` (17). Also: an unauthenticated principal, no user record, or a verifier that
  throws (logged) all find nothing; the list is ordered by team name. `DescribeInvitationAsync` is the shared builder.
- [x] **4. Store seam, tests first.** `TeamServiceBase.GetInvitationsByEmailAsync` over a protected virtual that
  returns nothing; `TeamServiceCompleteness` reports it only when the option is set; the startup check passes
  that in.
  Done: `TeamServiceCompleteness.Find` gained an overload with `invitationsByEmail`; the old one passes false.
- [x] **5. MongoDB, tests first.** `ITeamRepository.GetByInvitedEMailAsync` (default nothing), `TeamRepository`
  over a new `Members.Invitation.EMail` index, `TeamServiceRepositoryBase` override; `InvitationRepositoryCheck`
  reports a repository without it when the option is set. Check the query uses the index.
  Done: index `TeamMemberInvitationEMail`. Tharga.MongoDB exposes no collation on reads, so the match is a
  case-insensitive anchored pattern (moved from `UserRepository` into a shared `EMailMatch`), which reads index keys
  rather than seeking. No MongoDB server in the suite: the filter is checked by rendering it, the index by its source.
- [x] **6. Hook, tests first.** `TeamManagementService.AddMemberAsync` calls each `ITeamInvitationObserver` after
  the invitation is created; a throwing observer is logged and does not undo it. Registered like
  `ITeamAccessRequestObserver`.
  Done: named `InvitedAsync(TeamMemberInvited)`, since inviting an address again renews its invitation and is
  reported too. New constructor parameter appended last; the Blazor registration's argument list passes it
  (`TeamServiceResolutionTests.AHostsInvitationObserver_IsToldOfAnInvitation`). Backend committed as `700fab30`.
- [x] **7. Blazor, tests first (bUnit).** `TeamInviteView` lists the matched invitations when no code is presented
  (Accept, Decline, expired shown as expired, empty message unchanged). `PendingInvitationsBadge`: open count,
  link through `InvitePathResolver`, hidden at zero. Text keys in catalogues listed in `All`.
  Done: declining from the list stays on the page and removes the row; the badge has a public `RefreshAsync()`.
  New catalogue `PendingInvitationsBadgeText` (one, many); the list reuses `TeamInviteViewText`.
- [x] **8. Docs.** README storage-seam table and startup-check paragraph; the invitations section in
  `docs/articles`, with the verified-address condition and an example.
  Done: implementation guide *Showing a signed-in user their invitations* (switching on, provider claims, where it
  appears, the observer, using the service directly, stores and decorators); README *Invitations*; the three
  package readmes.
- [x] **9. Version.** `MAJOR_MINOR` 4.17 → 4.18 in `.github/workflows/build.yml`, with a note naming the new
  interface members an implementer must add.
- [~] **10. Close-out.** Clean build with no warnings, full suite, `dotnet outdated` again, then stop for the
  user to test from the pushed branch.
  Done so far: `--no-incremental` build 0 warnings, 0 errors; full suite 19,850 passed, 0 failed; `dotnet outdated`
  finds only the analyzer's deliberate `Microsoft.CodeAnalysis.CSharp` 4.8.0 hold. Waiting on: push approval, then the
  user's test.

## Last session

2026-12-09: branch created, packages updated and committed, design decided with the user (see
`feature.md` → *Decisions*), steps 2 to 9 done. Next: finish step 10, push, and the user tests from the branch.

## README changes (done in step 8)

- `Tharga.Team/README.md`: a row for the new store member in *TeamServiceBase: what you must override*, and the
  startup check covering it when `InvitationOptions.VerifiedEMail` is set.
- `Tharga.Team.MongoDB/README.md`: the new repository member and index.
