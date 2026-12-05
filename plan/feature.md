# Team state can be resolved outside a circuit again (#611)

## Goal

Constructing `TeamStateService` never throws, in whatever scope it is resolved. Since 4.15.1 its constructor subscribes to
`NavigationManager.LocationChanged` when a team entry service is registered and `TeamEntry.StepUpOnNavigation` is on (the defaults).
Subscribing asserts that the navigation manager is initialised, which it is not on a plain HTTP request, so a host that resolves
`ITeamStateService` from middleware or an authorization handler answers those requests with a 500.

## Scope

- `TeamStateService` starts following navigation the first time a step-up waits for it, which happens inside a circuit, and stops only if it started.
- No change to what step-up on navigation does.

## Acceptance criteria

- Constructing and disposing `TeamStateService` with an uninitialised `NavigationManager` does not throw.
- A step-up that waits is still done when the caller moves to another page, including when the service was built before the circuit started.
- `StepUpOnNavigation = false` still never sends anyone anywhere on navigation.
- The existing step-up tests from #602 pass unchanged.

## Done when

The above holds on net10.0 and net11.0, released as a patch so hosts on 4.15.1 can move off it.
