# Feature: a clean build without the intermittent BL0013 (Tharga/Team#639)

## Goal
Every clean Release build is free of warnings. `AccessSimulationState` read the authentication state in six places
and suppressed BL0013 at one; the analyzer reports once per class at whichever call it reaches first, so a build was
sometimes clean and sometimes not.

## Change
One private helper, `PrincipalAsync`, holds the only `GetAuthenticationStateAsync` call and the only suppression,
with its reason on one line. The six methods read the caller through it. Behaviour is unchanged: each still reads
the state afresh at its call and keeps nothing.

## Acceptance criteria
- Repeated clean Release builds show no warnings.
- The full suite passes; the simulation tests cover the six methods.

## Done when
The PR is merged.
