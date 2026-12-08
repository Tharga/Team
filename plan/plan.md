# Plan: a clean build without warnings (Tharga/Team#625)

## Branches
- Team: `chore/625-clean-build-warnings`

## Steps
- [x] 1. NuGet update check - nothing to apply; only the recorded holds are behind. No deps commit.
- [x] 2. Clean Release build: 18 warnings, 0 errors - matches the issue (list in feature.md).
- [x] 3. CS1574: the three `ShowAssigneePicker` docs point at `CaseExtras`.
- [x] 4. Test warnings: `AuditTargetFilterTests.PinnedTo` carries the one BL0005 suppression; `FakeAuthState` and `ChangingAuthState` hold their state and pass it when raising the change, so BL0013 is fixed, not suppressed; `SessionCircuitTests.IsAuthenticatedAsync` carries its BL0013 suppression for the three reads; BL0016 suppressed around each of the five Moq setups. Every reason is one line, as the shipped suppressions are.
- [x] 5. Clean Release build: 0 warnings, 0 errors. Full suite: 19,684 passed, 0 failed (net10.0 and net11.0).
- [~] 6. Commit, push; close-out on the user's word

## Notes
- No tests to write first: the shipped change is a doc reference, and the rest is test code.
