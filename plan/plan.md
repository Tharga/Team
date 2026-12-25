# Plan

- [x] 1. Move `GrantCeiling` and `TeamScopePolicy` to `Tharga.Team`, forwarded, so the reads can use the one rule
  - Namespace kept, and forwarded from `Tharga.Team.Service` as `ITeamPrincipalAccessor` and `TeamAccess` were: a host can update one package before another.
- [x] 2. Tests first: every read, for a reader, an oversight caller, a consented caller and an administrator
  - One test holds the reads and `ExtendInvitationAsync` to the same answer for eight kinds of caller.
- [x] 3. Leave the code out in `TeamManagementService`; the page's sharing rule uses the same method
  - By the caller's claims, like the pages and the mutations, so codes come for the selected team only.
  - A copy, made by reflection as the member type is the host's own. Compared by reference: a type equal by key hid the change.
  - The page offers and mails no link when the code is missing.
- [x] 4. Docs, version note (4.26)
- [x] 5. Break each rule once and see a test fail; clean build; full suite on both frameworks
  - 15 of 15 noticed. 0 warnings. 10,865 tests on each framework.

## Before the release

- A repair release has a second half (shared instructions): ask which published versions to tag, if any, and how many.
- Keep the time between pushing this branch and releasing short: the branch is public.

## Last session

Implementation complete, committed locally. Next: the owner tests, then the pull request.
