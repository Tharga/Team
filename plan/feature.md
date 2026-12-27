# Feature: UI guidelines for applications on Tharga.Team

Issue: Tharga/Team#682

## Goal

Applications on Tharga.Team look and work alike, because one article says how to compose their pages and the sample
application follows it.

## Scope

- A new article, `docs/articles/ui-guidelines.md`, linked from the table of contents, the article index, the
  implementation guide and the README.
- The practices listed in the issue: one page per subject, tabs with an address, redirects from old addresses, links
  that leave the application, text to copy, filled-in instructions, and hiding what the user may not use.
- **A Quilt4Net page in the Developer menu** (added by the user): `Quilt4NetPanel` at `/developer/quilt4net`, with the
  Quilt4Net icon, behind the Developer role, so the application is monitored and controlled from one place.
- Which components are whole pages and which are parts, and a suggested menu for team, user and developer.
- The sample follows the article: an `/api` page (Keys, REST, MCP) and a Quilt4Net page.

## Out of scope

- New components or public API in the packages. The libraries get no reference to Quilt4Net; only the sample does.

## Acceptance criteria

- [ ] The article covers every practice above, with code to copy that is taken from the sample.
- [ ] `/api` in the sample has the three tabs, each with an address; `/api-keys` redirects to it.
- [ ] `/developer/quilt4net` shows the panel and its icon in the menu, for Developers only, and the sample still starts
      with no Quilt4Net key.
- [ ] API calls below `/api` are still answered as API calls, and `/api` itself as a page.
- [ ] Clean build without warnings, full test suite passes, and the docs site builds.

## Done condition

The user has read the article, tried the sample, and said it is done.
