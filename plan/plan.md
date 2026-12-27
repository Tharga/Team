# Plan

- [x] NuGet updates: Tharga.MongoDB 2.26.0, Tharga.Blazor 3.0.1, bunit 2.16.3. 21,926 tests pass, no warnings.
      Held as recorded: the 11.x line on net10.0, Swashbuckle on net10.0, Serilog.AspNetCore in the sample, and
      Microsoft.CodeAnalysis.CSharp.
- [~] Confirm the plan with the user, and compare it with the page the user gave as the example.
- [ ] Sample: `/api` page with Keys, REST and MCP tabs; redirect from `/api-keys`; menu entry.
- [ ] Sample: Quilt4Net.Toolkit.Blazor, a Developer menu section, and `/developer/quilt4net` with its icon.
- [ ] Try the sample in the browser: tabs, addresses, redirect, icon, and that a user who is not a Developer sees none of it.
- [ ] Article `docs/articles/ui-guidelines.md`, with links from the table of contents, index, implementation guide and README.
- [ ] Full build, full test suite, docs site build.

## Findings

- `Quilt4NetPanel` takes the first tab in `SelectedTab` but does not report a change of tab, so a link can open a tab
  while choosing one does not update the address.
- The panel hides a tab whose feature is not registered, so a host can place it before it uses every feature.

## Last session

Updates done and the plan written. Next: the user's confirmation, then the sample pages.
