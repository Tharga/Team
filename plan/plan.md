# Plan: two tests that fail under full-suite load (#618, #619)

Branch: `fix/618-619-flaky-tests` (from `master` at 01f9cbdf, with #617 merged)

## Steps

- [x] 1. NuGet update: nothing new beyond the documented holds (checked earlier today; nothing merged since changed
      packages).
- [x] 2. Find the causes (see `feature.md`): a wall-clock deadline in the AI factories; bUnit's one-second default
      wait against a cold first load. Both reproduced.
- [x] 3. #619: `TestAssemblySetup` sets `BunitContext.DefaultWaitTimeout` to 10 s in a module initializer. Six copies
      at once, two rounds: no failures (before: 9, 5 and 7 per round), and the same 52 s per copy. A single run is
      14 s; no test waits out the timeout.
- [x] 4. #618: `ManualClock` in both AI test projects (timers fire only when moved on); the fake servers can hold a
      request open; `AProviderThatDoesNotAnswerInTime_IsSaidSo` in each, written first (it could not compile). Both
      factories take an optional `TimeProvider` and keep the list deadline on it; the registrations pass the host's
      when it registered one. 36 Anthropic and 34 OpenAI tests pass on net10.0 and net11.0.
- [~] 5. Full test suite.
- [ ] 6. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #618`, `Closes #619`,
      and a comment on #619 correcting its "7 s when it passes".

## Notes

## README / docs changes needed

None: test-only for #619; for #618 an optional constructor parameter on internal factories.
