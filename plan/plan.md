# Plan: background work that runs as a member (#655)

## Steps

- [x] 1. Branch `feature/655-act-as-member` from master (4.22.0 is tagged, so this is 4.23), NuGet check.
  - Nothing to apply: only held packages are behind.
- [x] 2. One shared rule for "may this person still act in this team", taken out of `ApiKeyAuthenticationHandler`. No change in
  behaviour; its existing tests are the proof.
  - `MemberStanding`, and `TeamGrantClaims` for the claims a grant is issued as, so a request and the scope cannot differ.
- [x] 3. `IBackgroundMemberScope`, the ambient holder and both principal accessors, tests first: allowed, refused, lost access,
  nesting, parallel work, work outliving the scope, request and circuit.
  - Somebody who lost their access becomes an identity that is not signed in and has no subject, rather than nobody, so the
    refusal in the audit log still names them and their team. Four deliberate breaks of the code were each caught by a test.
- [x] 4. `IUserService.GetCurrentUserAsync()` answers the member, with no activity, name or directory id written, tests first.
- [x] 5. Audit: one mapping from sign-in to source, `Background` for the member, the declared correlation id, tests first.
- [x] 6. Registration, the architecture test and the analyzer test for injecting it, and the sample job.
  - `SampleMemberJob`, started from `/team-audit`. The sample starts and serves its pages; the button needs a sign-in.
- [x] 7. Full build without warnings, full test suite on both targets.
  - 20,774 passed, none skipped; no warnings on a `--no-incremental` build.
- [x] 8. Docs: `implementation-guide.md` (a section beside "Auditing background work"), `architecture.md`,
  `Tharga.Team.Service/README.md`, `MAJOR_MINOR` 4.23 with its note.
- [ ] 9. Close-out when the user says done: NuGet re-check, archive, `git rm -r plan`, final commit, PR `Closes #655`.

## Found on the way, not part of this

`ApiKeyAuthenticationHandler` passes the team and the key id in the wrong order when it records a disabled key, or a key of a
deleted team, so the entry is filed under the key's id instead of the team. Needs its own issue.

## Last session

2026-12-16: plan confirmed by the user (entry guard left out, members only, ten seconds). Built, documented and green. Next: the
user tries it in the sample, then step 9.
