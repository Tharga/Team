# Plan: retire a team's previous mail address at once (#563, part 2)

Branch: `feature/563-retire-previous-address` (from `master` at c792f682)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked earlier today; nothing merged since changed
      packages).
- [x] 2. Tests: `RetirePreviousAddressTests` (Email; seven: new primary and no secondary, an older secondary too, a
      team with no key, mail to the old key to the postmaster as retired, the new key reaches the team, the prefix
      kept, the audit attribute), one MongoDB rotation test with now, three view tests (the choice and its warning,
      retiring at once, cancel). Written before the code; they could not compile without it.
- [x] 3. `ITeamMailboxService.RotateKeyRetiringPreviousAsync` (`mailbox:manage`, audited as a change); the service
      shares one rotation with `RotateKeyAsync`, keeping the previous key for the period or for none.
- [x] 4. `TeamMailRotateDialog` replaces the plain confirmation: the same text and buttons, a checkbox to stop the
      current address at once, and the warning when chosen (the accept turns red). Two text keys. The dialog guard's
      floor of `Confirm` calls went from 20 to 15: it proves the scan works, and this confirmation is now a footer.
- [x] 5. Docs: *Rotating*, the scope table and the view in `team-email.md`; the Email README line.
      188 Email, 18 MongoDB, 1,702 Blazor and 46 Service tests of the touched areas pass on net10.0 and net11.0.
- [~] 6. Full test suite.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #563`.

## Notes

## README / docs changes needed

`team-email.md` (*Rotating*, the scope table, the view).
