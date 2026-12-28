# Team selector: the open list is as wide as its widest team

GitHub issue: Tharga/Team#684

## Goal
A team name never wraps in the open list of `TeamSelector`.

## Scope
The width rule in `TeamSelector.razor`. It must reach the list where Radzen puts it: directly under `body`. No new public API, so a patch.

## Acceptance criteria
- The rule matches the open list outside the selector, and no other drop-down's list.
- The list stays inside a narrow window.
- A test fails if the rule stops matching.

## Done when
The full suite passes, the build has no warnings, and the sample shows it in a browser.
