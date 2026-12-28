# The tab in use carries its team on plain requests

GitHub issue: Tharga/Team#685

## Goal
A download, a picture or a `fetch` made from the tab in use goes to the team that tab shows, whatever another tab chose last.

## Scope
The browser half: a tab writes its own team to the shared `selected_team_id` cookie when it opens in front, becomes visible or gets focus. No new public API, so a patch.

Not covered: a request made by a window that is not in use, side by side with one that is.

## Acceptance criteria
- Two tabs on two teams: a plain request from each, while in use, is given that tab's team.
- A tab without a team of its own leaves the cookie alone, and an unchanged cookie is not written again.
- A host changes nothing.
- The implementation guide says which team a plain request and a new tab get.

## Done when
The full suite passes, the build has no warnings, and the sample shows it in a browser.
