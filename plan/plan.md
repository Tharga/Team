# Plan: background work that runs as a member (#655)

## Steps

- [x] 1. Branch `feature/655-act-as-member` from master (4.22.0 is tagged, so this is 4.23), NuGet check.
  - Nothing to apply: only held packages are behind.
- [ ] 2. One shared rule for "may this person still act in this team", taken out of `ApiKeyAuthenticationHandler`. No change in
  behaviour; its existing tests are the proof.
- [ ] 3. `IBackgroundMemberScope`, the ambient holder and both principal accessors, tests first: allowed, refused, lost access,
  nesting, parallel work, work outliving the scope, request and circuit.
- [ ] 4. `IUserService.GetCurrentUserAsync()` answers the member, with no activity, name or directory id written, tests first.
- [ ] 5. Audit: one mapping from sign-in to source, `Background` for the member, the declared correlation id, tests first.
- [ ] 6. Registration, the architecture test and the analyzer test for injecting it, and the sample job.
- [ ] 7. Full build without warnings, full test suite on both targets.
- [ ] 8. Docs: `implementation-guide.md` (a section beside "Auditing background work"), `architecture.md`,
  `Tharga.Team.Service/README.md`, `MAJOR_MINOR` 4.23 with its note.
- [ ] 9. Close-out when the user says done: NuGet re-check, archive, `git rm -r plan`, final commit, PR `Closes #655`.

## Last session

Plan written 2026-12-16, waiting for the user to confirm it before any feature code.
