# Ready-made API components

GitHub issue: Tharga/Team#687

## Goal
A host shows everything about calling the application from code without building the pages itself.

## Scope
- `ApiRestView` and `ApiMcpView`, each on its own on any page, and `ApiCopyBlock`, which both use.
- `IApiToolCatalog` in Tharga.Team.Service, implemented by Tharga.Team.Mcp, so that a host without MCP does not take on that package.
- `ApiView`, which combines them with `ApiKeyView` in tabs. Needs `AddressTabs` from Tharga.Blazor 3.1 (Tharga/Team#686).

New public API, so version 4.27.

## Acceptance criteria
As listed in the issue. Decided: a tab the page does not set is shown when the application has what it is about.

## Done when
Each point in the issue has a test, the sample uses `ApiView`, the guidelines show both ways, the full suite passes, and the build and the docs have no warnings.
