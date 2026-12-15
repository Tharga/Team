# Feature: the user menu's theme entry shows the current theme

Issue: [Tharga/Team#656](https://github.com/Tharga/Team/issues/656). Branch: `feature/656-theme-entry-style`.

## Goal

The theme entry in the user menu shows which theme is in use: its icon, "Theme" and "Light" or "Dark". A host that
offers only light and dark no longer gets a "Dark mode" switch instead.

## Scope

1. `LoginDisplay` draws one theme entry for every provider, the one it drew for a provider that can follow the system.
2. `TeamMenuText.DarkMode` (`team.menu.darkMode`) goes, since nothing shows it.
3. Docs, XML docs, the sample's translation, and the version note.

## Decisions

- **No switch and no setting** (the user, 2026-12-15). The issue asked for `o.Blazor.Preferences.ThemeEntry` with the switch
  as the default; instead every host gets the current-theme form. So a host upgrading sees the entry change.
- **The text key is removed, not marked obsolete.** Every declared key must be in its catalogue's `All`, so an obsolete one
  would still be given to hosts to translate. It was new in 4.19. A host that names `TeamMenuText.DarkMode` removes the line.
- **User menu only.** The title-bar selector already shows the current theme's icon and names it in its tooltip.
- **No new texts or icons.** `team.userTheme.theme`, `.light` and `.dark` exist.
- **Version:** part of 4.21 while that is unreleased. If 4.21.0 is published first, this raises it to 4.22, because a
  public member is removed.

## Watch out for

`LoginDisplay` renders the entry also when the theme is not placed in the user menu, and has no theme loaded then, so the
entry must not read it unchecked.

## Target architecture

Neutral: one entry instead of two in an existing component. No service, port, package or authorization.

## Acceptance criteria

- With a provider that cannot follow the system, the entry shows the theme's icon, "Theme" and "Light" or "Dark", and no
  switch. A click changes to the other theme and back, never to "Follow the system".
- With one that can, nothing changes.
- The entry follows a theme changed elsewhere.
- The menu renders for every placement, and for a provider with nothing to switch or one that fails.
- Clean `--no-incremental` build with no warnings; full suite passes; test count read.

## Done when

The criteria are met, the user has looked at it in the sample, and the PR `Closes #656` is open.
