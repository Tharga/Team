# Feature: a clean build without warnings (Tharga/Team#625)

## Goal
A clean Release build of `Tharga.Team.sln` shows no warnings, so a new one stands out. Incremental builds hid
18 of them, because only changed projects compile again.

## Scope
- Shipped (`Tharga.Team.Blazor`), 6 (3 x 2 targets): `CS1574` in `SupportAcrossTeamsView`, `SupportCaseById` and
  `SupportUnassignedView`. The `ShowAssigneePicker` docs point at `Extras`; the parameter is `CaseExtras`.
- Tests (`Tharga.Team.Blazor.Tests`), 12:
  - `BL0005` in `AuditTargetFilterTests` (x2 targets): the tests set `PinnedFilter` on a view they never render,
    to read the query it builds. Deliberate: suppressed once, in a helper, with its reason.
  - `BL0013` (net11.0): two test providers raise their change with `GetAuthenticationStateAsync()`; they now hold
    their state and pass it, so there is nothing to suppress. `SessionCircuitTests` reads the framework's provider
    to see the person signed out; deliberate, one helper with the suppression and its reason.
  - `BL0016` (net11.0) in five test classes: each is a Moq setup naming `InvokeAsync`, which calls nothing.
    Suppressed at each setup with its reason.

## Acceptance criteria
- `dotnet build Tharga.Team.sln -c Release --no-incremental`: 0 warnings, 0 errors, both targets.
- Full suite passes.
- Suppressions are one-line reasons with `#pragma warning disable/restore` around the smallest span, as the
  existing ones in `Tharga.Team.Blazor` are.

## Done when
The PR is merged.
