# Feature: a member is never added twice (#641)

## Goal

Two overlapping adds of the same person leave one row, and a team that already holds someone twice stops breaking the
pages that list members.

## Scope

- The MongoDB store's `TeamRepository.AddMemberAsync` becomes one conditional `$push`: it adds only while the team is
  live, no row has the member's key, and, for an invitation, no open invitation goes to the same address. A second
  overlapping add matches nothing and changes nothing.
- `AddMemberAsync` on the service keeps its signature and treats "already there" as done.
- Reads collapse rows sharing a member key, first row wins: in the MongoDB team entity (`TeamEntityBase.Members`) and in
  `TeamServiceBase.GetMembersAsync`.
- A fix with no new public API: a 4.19 patch.

## Decisions

- **The address is part of the write's condition too** (decided 2026-12-10), so a double-submitted invite leaves one
  link. Matched exactly in the database filter; differently-cased addresses are still caught by the existing read-first
  renewal, only not when two race.
- **Collapse on read** (decided 2026-12-10). The first row is the one every positional update already changes, and
  removing a member already drops every row with the key, so stored duplicates become harmless without a cleanup.
- **A row with no key is never collapsed**, and an add with no key is not conditioned on the key, so legacy rows without
  a key do not block adds.
- `ITeamRepository` is unchanged: hosts with their own repository keep compiling. Its docs say what the built-in add
  checks.

## Acceptance criteria (from the issue)

- Two adds for the same key leave exactly one row.
- An add for a key already present, in any state, leaves the existing row unchanged.
- A team already holding a duplicate is served with one row per key.

## Done when

Implemented and tested, full suite green on net10.0 and net11.0, clean build without warnings, docs updated, and the
pull request closes #641.
