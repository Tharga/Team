# Plan: a team's own mail address prefix (#563, part 1)

Branch: `feature/563-team-mail-prefix` (from `master` at 3ff2baf3)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #606's close-out today; nothing merged since
      changed packages).
- [~] 2. Failing tests first: `TeamMailPrefix` (shape, normalising, length); addresses (made with a team prefix; read
      through any prefix only when allowed; suffix and accepted formats; flagged as read through a team prefix);
      routing (unknown key through a team prefix leaves the next address to decide; live and retired keys); the
      service (set, clear, refuse when not allowed or malformed, issue the first key, every address uses it, the
      contract reports it); MongoDB (set and get; the write leaves keys and revision alone); the contract shape;
      the view and its dialog.
- [ ] 3. `TeamMailPrefix`, `TeamMailAddress` and `MailRoute`.
- [ ] 4. Store port (`GetPrefixAsync` / `SetPrefixAsync` with defaults), MongoDB, the test store.
- [ ] 5. Service, `ITeamMailboxService.SetPrefixAsync`, `TeamMailAddresses.Prefix` / `PrefixMaxLength`, the option.
- [ ] 6. View and dialog, text keys.
- [ ] 7. Docs: `team-email.md`, the Email README.
- [ ] 8. Full test suite.
- [ ] 9. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Refs #563`.

## Notes

- The issue suggested keeping an old prefix routing through a retirement period. Routing by key covers that for as
  long as the key lives, which was put to the user with the plan and taken (2026-12-05).
- Opt-in (`AllowTeamPrefix`, default off) is this session's call: a team's word on the host's domain is the host's to
  allow. Raised with the user in the report.

## README / docs changes needed

`team-email.md` and `Tharga.Team.Email/README.md`.
