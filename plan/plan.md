# Plan — #611 team state outside a circuit

Branch `fix/611-team-state-outside-circuit` from origin/master 34d289b.

## Steps

- [x] **0. Packages.** `dotnet list package --outdated` across the solution: nothing to take. Every entry is an 11.x version kept for the net11.0 target by the .NET 11 rule, or MailKit 5 (held, #469); master took its package pass in #609.
- [x] **1. Subscribe lazily.** The constructor no longer subscribes. `WaitFor` calls `ListenForNavigation` when a step-up starts waiting; it subscribes once (guarded by `Interlocked`), and leaves it for the next wait if the navigation manager is still uninitialised. `Dispose` unsubscribes only if subscribed. `TeamStateServiceOutsideACircuitTests` (6): construct and dispose with an uninitialised navigation manager, a step-up waiting before the page started, a service built before the page started still stepping up on the next page, the option off, and nothing after dispose. Against the old code 5 of them fail (the option-off one passes either way). Blazor tests 3,566 green on net10.0 and net11.0.
- [~] **2. Full suite, then push and PR** once the user approves.
- [ ] **3. Close-out.** README/docs review (internal behaviour, no consumer-visible surface expected), issue #611 closed through the PR, repair-release questions for 4.15.1 (tag, range) before the release, remove `plan/`.

## Notes

- Local builds need the .NET 11 SDK: run `dotnet` with the repo as the working directory (`env -C <repo> dotnet …`), otherwise the `global.json` of whatever folder the shell is in decides the SDK, and one pinning SDK 10 makes net11.0 fail to restore.

## Last session

- 2026-12-05: steps 0–1 done; full suite running.
