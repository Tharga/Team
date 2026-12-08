# Feature: ScopeView roles as a searchable drop-down when they do not fit (Tharga/Team#632)

## Goal
A team with many roles gets the Roles selector on one line: a searchable drop-down with a checkbox per role,
instead of a bar of buttons wrapping over several lines and pushing the scope grid down. Few roles keep the bar.

## Decision (agreed 2026-12-08)
A parameter, not a measurement in the browser: `ScopeView.RoleSelector`, of a new `RoleSelectorLayout`
(`Auto` default, `Bar`, `DropDown`), as `TeamComponent.TeamLayout` does with `TeamListLayout`. `Auto` estimates
the bar's width from the roles' shown names (characters plus a few per button) and switches above a fixed
limit. No JavaScript, the same on the server before the page is interactive, testable, and a host can force
either form.

## Scope
- `RoleSelectorLayout` (public enum) and `RoleSelectorPresentation` (internal, pure rule) in Features/Scopes.
- `ScopeView`: the `RoleSelector` parameter; the drop-down (`Multiple`, `AllowFiltering`, case-insensitive,
  contains) whose items show `RoleLabel`'s text and carry the role identifier as value; `Change` recomputes.
- Docs: the parameter where `ScopeView` is documented.
- Version: new public API, so a minor (4.17 if 4.16.0 is released before this merges; otherwise it rides in 4.16).

## Unchanged
Value is the role identifier (`ScopeReference.PreselectedRoles` pre-selects as now); text is `RoleLabel`'s; a
change calls `RecomputeGrants()`; the "Roles" label and its key; simulation and `HiddenAccessLevels`.

## Acceptance criteria
- Few roles: the bar as today. Many roles: one line holding a drop-down; filter on the shown name; ticking and
  unticking recomputes the grid at once.
- `Bar` and `DropDown` force their form whatever the count.
- The member's held roles are pre-selected in the drop-down as in the bar.
- Full suite passes; clean build adds no warning.

## Done when
The PR is merged.
