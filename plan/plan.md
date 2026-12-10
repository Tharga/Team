# Plan: a member is never added twice (#641)

Branch: `fix/641-member-added-twice` (from `master` at the #645 merge, 4.19).

## Steps

- [x] 1. **Package updates up front.** Re-checked for the #645 close-out minutes before: only the 11.x line for net10.0
      references and the recorded holds. Nothing to apply.
- [x] 2. **The conditional add.** `TeamRepository.AddMemberAsync`: `$push` through the shared member write
      (`findAndModify`), filtered by `AddFilter` on a live team, no row with the member's key (when it has one), and no
      open invitation (`State == Invited`) to the same address (when it is an invitation). 4 tests in
      `TeamRepositoryAddMemberTests`.
- [x] 3. **Collapse on read.** Internal `TeamMemberRows.FirstPerKey` in `Tharga.Team` (now visible to
      `Tharga.Team.MongoDB`), used by the `TeamEntityBase.Members` init accessor and by `TeamServiceBase`'s roster read.
      4 tests in `TeamEntityDuplicateMemberTests` (one a BSON round trip through the driver), 2 in
      `DuplicateMemberRosterTests`. Full suite: 20,050 passed.
- [x] 4. **Docs.** `ITeamRepository.AddMemberAsync` remarks; the implementation guide's *Writing your own store?* note;
      the MongoDB README. Release notes go in the PR.
- [~] 5. **Verify and close out.** Waiting for the user's word to push and open the PR.

## Notes

- A patch: no new public API. `TeamMemberRows` is internal; `ITeamRepository` keeps its signatures.

## Last session

2026-12-10: fix and docs committed. Next: clean build, then push and PR on the user's word.
