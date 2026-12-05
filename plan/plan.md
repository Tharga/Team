# Plan: a team's own mail address prefix (#563, part 1)

Branch: `feature/563-team-mail-prefix` (from `master` at 3ff2baf3)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked at #606's close-out today; nothing merged since
      changed packages).
- [x] 2. Tests: `TeamMailPrefixTests` (Email; 57 per target: shape, normalising, room left by key and suffix;
      making; reading any prefix only when allowed, suffixes and accepted formats, look-alikes refused; routing; the
      service; the registration keeps the switch and refuses a format with no room; a store with no prefixes),
      three in `TeamMailKeyStoreTests` (MongoDB), six in `MailboxViewRenderTests`. Written before the code; they
      could not compile without it.
- [x] 3. `TeamMailPrefix` (core, public: `Normalize`, `IsValid`, `MaxLengthFor`, `MaxLength` 32). `TeamMailAddress`
      takes a team prefix (`{prefix}-`) and reads `{word}-{key}{suffix}` as a last resort when allowed, flagged
      `ByTeamPrefix`. `MailRoute` skips an unknown key read that way, so the next address decides.
- [x] 4. `ITeamMailKeyStore.GetPrefixAsync` / `SetPrefixAsync` with defaults (none; refuses). MongoDB:
      `TeamMailKeysEntity.Prefix`, set by a write filtered on the team only that sets nothing else. Test store too.
- [x] 5. `ITeamMailboxService.SetPrefixAsync` (`mailbox:manage`, audited): refuses when not allowed or malformed,
      issues the first key, stores the normalised prefix. `TeamMailAddresses.Prefix` / `PrefixMaxLength`; every
      address uses the prefix while allowed. `TeamMailboxOptions.AllowTeamPrefix`, copied by the registration, which
      refuses a key length and suffix that leave no room. The options' example domain is now `example.app`.
- [x] 6. `TeamMailAddressView`: the prefix row with *Change prefix* when allowed and `AllowChange`;
      `TeamMailPrefixDialog` (OK only for a valid prefix, Cancel last; passes the dialog guards). Nine text keys in
      `TeamMailAddressViewText`.
- [x] 7. Docs: *A team's own prefix* in `team-email.md`, the scope table and the view; a line in the Email README.
      304 Email, 16 MongoDB, 1,690 Blazor and 46 Service tests of the touched areas pass on net10.0 and net11.0.
- [~] 8. Full test suite.
- [ ] 9. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Refs #563`.

## Notes

- The issue suggested keeping an old prefix routing through a retirement period. Routing by key covers that for as
  long as the key lives, which was put to the user with the plan and taken (2026-12-05).
- Opt-in (`AllowTeamPrefix`, default off) is this session's call: a team's word on the host's domain is the host's to
  allow. Raised with the user in the report.

## README / docs changes needed

`team-email.md` and `Tharga.Team.Email/README.md`.
