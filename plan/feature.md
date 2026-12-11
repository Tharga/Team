# Feature: theme and language entries in the user menu (#648)

## Goal

`LoginDisplay`'s user menu can carry a light/dark switch and a language choice, each supplied by the host,
so a host no longer needs separate header buttons or its own replacement for `LoginDisplay`.

## Decisions (2026-12-11)

- **Two dedicated entries**, not a general action/slot mechanism. A general mechanism waits for a third kind of
  entry to be asked for (no building on spec).
- **Theme is a light/dark switch.** `UserTheme { Light, Dark }`; following the system can be added later as a value.
- **Registering the provider turns an entry on**, like `ShowTeam` follows the team service.
  `LoginDisplay.ShowTheme` / `ShowLanguage` (`bool?`) hide one anyway.
- **The language list opens a small dialog.** Radzen's profile menu has no nested items.
- Tharga does not own the theme or the language: the host's provider reads and applies them (cookie, profile,
  page reload are the host's business).

## Scope

- `IUserThemeProvider` (`GetAsync`, `SetAsync(UserTheme)`), `UserTheme`.
- `IUserLanguageProvider` (`GetAsync` → `UserLanguageChoices`, `SetAsync(string)`, null = follow the site),
  `UserLanguage(Code, Name)`, `UserLanguageChoices { Languages, SiteLanguage, Choice }`.
- `o.Blazor.AddUserThemeProvider<T>()`, `o.Blazor.AddUserLanguageProvider<T>()`, registered scoped.
- `o.Blazor.UserMenu`: `OfferFollowSiteLanguage` (default true), `Placement` (before or after the host's items,
  default before).
- `LoginDisplay`: the two entries, `ShowTheme` / `ShowLanguage`. A provider that fails to read hides its entry
  and is logged; the menu itself never fails because of it.
- `UserLanguageDialog`: Follow the site's language (first, unless turned off), then the host's languages, the
  current choice marked, Save and Cancel.
- Text keys: `TeamMenuText.DarkMode`, `TeamMenuText.Language`, `UserLanguageDialogText`.
- Sample: a theme provider over Radzen's theme service, a demo language provider.
- Docs: implementation guide, Blazor README, the 4.19 note in `build.yml`.

## Acceptance criteria

- With no providers registered, the menu is unchanged.
- With the theme provider, the switch shows the current theme and a click changes it through the provider.
- With the language provider, the menu lists the host's languages and Follow the site's language, marks the
  current choice, and applies a change through the provider. Returning no languages hides the entry.
- Every new text has a key.

## Done when

All criteria hold under tests, the full suite passes with a warning-free build, the docs are updated, and the PR
closes #648.
