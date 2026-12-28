# UI guidelines: tell users what is new

GitHub issue: Tharga/Team#690

## Goal
Applications on Tharga.Team tell their users what a new version brought, in the same way.

## Scope
The UI guidelines and the sample: a badge in the title bar, a page of releases, a link from About, and a personal setting that turns the badge off. The notes are read from Quilt4Net by the sample. No change to the libraries, and no dependency on Quilt4Net in them.

Not covered: a release notes tab in the Quilt4Net panel, which is Quilt4/quilt4net-dotnet#243.

## Acceptance criteria
- The badge counts the releases after the user's last seen version, up to the running one, and is gone when there are none.
- Opening the releases page shows them and counts them as seen.
- With the setting off there is no badge, and the page can still be opened from About.
- The sample shows it without a Quilt4Net key.

## Done when
The full suite passes, the build and the docs have no warnings, and the sample shows it in a browser.
