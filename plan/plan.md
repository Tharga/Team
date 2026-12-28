# Plan

- [x] NuGet updates: Tharga.MongoDB 2.26.0, Tharga.Blazor 3.0.1, bunit 2.16.3. 21,926 tests pass, no warnings.
      Held as recorded: the 11.x line on net10.0, Swashbuckle on net10.0, Serilog.AspNetCore in the sample, and
      Microsoft.CodeAnalysis.CSharp.
- [x] Confirm the plan with the user, and compare it with the page the user gave as the example.
      Plan confirmed 2026-12-28. The example page was signed out both times, so the comparison is still to do.
- [x] Sample: `/api` page with Keys, REST and MCP tabs; redirect from `/api-keys`; menu entry.
- [x] Sample: Quilt4Net.Toolkit.Blazor, a Developer menu section, and `/developer/quilt4net` with its icon.
- [x] Try the sample in the browser: tabs, addresses, redirect, icon, and that a user who is not a Developer sees none of it.
- [x] Article `docs/articles/ui-guidelines.md`, with links from the table of contents, index, implementation guide and README.
- [x] Full build, full test suite, docs site build.

## Findings

- `Quilt4NetPanel` takes the first tab in `SelectedTab` but does not report a change of tab, so a link can open a tab
  while choosing one does not update the address.
- The panel hides a tab whose feature is not registered, so a host can place it before it uses every feature.
- The breadcrumb links every level of an address, so `/developer` needs a page; it redirects to `/developer/quilt4net`.
- Checked in the browser: deep links, tab addresses without new history entries, both redirects, copying, the Keys tab
  hidden without `apikey:manage`, and the Developer section and page refused in demo mode.
- Not checked: the Quilt4Net tabs that need a key, and the message when the browser refuses to copy.

## Last session

2026-12-28: sample pages and article done. Clean build, 21,976 tests pass, docs site builds without warnings. Next: push
when approved, the user's test, then close-out (NuGet re-check, archive the plan, pull request).
