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
- [~] 4. **Docs.** `ITeamRepository` remarks; the MongoDB README; release notes in the PR.
- [ ] 5. **Verify and close out.** Clean build, full suite on both targets, `plan/` removed, PR.

## Notes

## Last session

2026-12-10: plan written, decisions in `feature.md`. Next: step 2.
