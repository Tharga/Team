# Feature: the user menu's theme entry can show the current theme

Issue: [Tharga/Team#656](https://github.com/Tharga/Team/issues/656). Branch: `feature/656-theme-entry-style`.

## Goal

A host that offers only light and dark can show which theme is in use ("Theme", "Light" or "Dark" and its icon) in the
user menu, instead of a "Dark mode" switch. A provider that can follow the system already gets that form.

## Scope

1. `ThemeEntryStyle` with `Switch` and `Current`, and `PreferenceOptions.ThemeEntry`, default `Switch`.
2. `LoginDisplay` draws the entry it already has for three themes when the host asks for `Current`.
3. Docs, READMEs, XML docs, the sample, and the version note.

## Decisions

- **The setting is for a provider with two themes.** One that can follow the system always gets `Current`, whatever the
  setting says, because a switch cannot show three themes.
- **User menu only.** The title-bar selector already shows the current theme's icon and names it in its tooltip.
- **No new texts or icons.** `team.userTheme.theme`, `.light` and `.dark` exist, so a host that translates them is done.
- **The sample uses `Current`,** so the new form can be seen there.
- **Version:** part of 4.21 while that is unreleased. If 4.21.0 is published first, this raises it to 4.22.

## Watch out for

`LoginDisplay` renders the entry also when the theme is not placed in the user menu, and has no theme loaded then. The
three-theme entry reads it without a check, so choosing `Current` on the setting alone would break the menu for
`Hidden` and `TitleBar`.

## Target architecture

Neutral: one display option on an existing options type. No service, port, package or authorization.

## Acceptance criteria

- With `Current` and a provider that cannot follow the system, the entry shows the theme's icon, "Theme" and "Light" or
  "Dark", and no switch. A click changes to the other theme and back, never to "Follow the system".
- The entry follows a theme changed elsewhere.
- With `Current`, the menu renders for every placement, and for a provider with nothing to switch or one that fails.
- With the default, every existing test passes unchanged.
- The setting reaches the component through `AddThargaTeam`.
- Clean `--no-incremental` build with no warnings; full suite passes; test count read.

## Done when

The criteria are met, the user has looked at it in the sample, and the PR `Closes #656` is open.
