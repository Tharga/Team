# Feature: theme and language, in the title bar or the user menu

Issue: [Tharga/Team#648](https://github.com/Tharga/Team/issues/648). Branch: `feature/648-user-menu-entries`, the
branch of PR #650, which another session opened on 2026-12-11. This work goes on top of it, before 4.19 is released.

## Goal

A host picks, separately for the theme and the language selector, where each one shows: in the title bar, in the user
menu, in the user menu when signed in and the title bar when signed out, or nowhere. A visitor who is not signed in can
then still switch theme and language, which is why hosts put these controls in the title bar to begin with. A host that
wants its own selectors hides ours and builds its own.

## What PR #650 already has

- `IUserThemeProvider` (light or dark) and `IUserLanguageProvider` (languages, the site's language, the user's choice),
  registered with `o.Blazor.AddUserThemeProvider<T>()` / `AddUserLanguageProvider<T>()`. Registering is what shows an entry.
- Menu entries only: a dark-mode switch, and a language entry opening `UserLanguageDialog` (public), with "Follow the
  site's language" first unless `o.Blazor.UserMenu.OfferFollowSiteLanguage` is off.
- `o.Blazor.UserMenu.Placement`: before or after the host's `AddMenuItem` items. `LoginDisplay.ShowTheme` /
  `ShowLanguage` hide an entry.
- Text keys `team.menu.darkMode`, `team.menu.language`, `team.userLanguage.*`; a throwing provider hides its entry.
- **Signed out, nothing shows:** `LoginDisplay` renders only the Login button.

## Decisions (2026-12-12, with the user)

- **One placement setting per selector**, four values: hidden, title bar, user menu, and user menu when signed in with
  the title bar when signed out. The setting decides where it shows; registering a provider no longer does.
- **Default "user menu or title bar" for both** (the user, 2026-12-12). Consequence: with the built-in Radzen theme
  provider, a host upgrading gets the theme control without configuring anything, so the release notes say so and how
  to turn it off (`Hidden`). The Radzen provider shows nothing when the current theme has no known light/dark pair, or
  there is no Radzen `ThemeService`. The language selector still needs the host's provider: without one it shows
  nothing, at any placement.
- **`LoginDisplay` renders the title-bar controls itself,** just left of the avatar or the Login button, in both
  signed-in and signed-out states. No markup change for a host.
- **Customising = hide ours and build your own.** The two title-bar controls are public components a host can also
  place anywhere itself, and the providers and `UserLanguageDialog` stay public for a host's own controls.
- **Built-in theme provider over Radzen's `ThemeService`,** replaceable with `AddUserThemeProvider<T>()`: dark is the dark
  version of the current Radzen theme and back. It follows `ThemeChanged`, so a theme the cookie theme service applies
  after the first render still shows correctly.
- **Light / Dark / Follow the system, opt-in by the provider.** A provider that can follow the system says so; then the
  control cycles through the three instead of switching two. The Radzen default cannot, so it switches.
- **The providers serve anyone, signed in or not.** Their docs say so; a provider that keeps the choice in the user's
  profile when signed in and in a cookie otherwise decides that itself.
- **Unreleased names may still change:** `o.Blazor.UserMenu` becomes `o.Blazor.Preferences` (it is no longer only about
  the menu). No version raise: 4.19 is not tagged.

## Scope

1. Options: `PreferencePlacement` (`Hidden`, `TitleBar`, `UserMenu`, `UserMenuOrTitleBar`), `o.Blazor.Preferences`
   with `Theme`, `Language`, `OfferFollowSiteLanguage`, `MenuPosition` (before or after host items); validation at
   startup.
2. Theme: `UserTheme.System`, the provider's "can follow the system", the Radzen default provider, the `ThemeSwitch`
   component (title bar), the menu entry (switch or three-way).
3. Language: the `LanguageSelector` component (title bar: current language, opens the dialog), the menu entry as in #650.
4. `LoginDisplay`: title-bar controls in both states, menu entries when signed in, per placement.
5. Texts: keys for the title-bar tooltips and the three theme names.
6. Sample, implementation guide, READMEs, the 4.19 note, and PR #650's description rewritten as release notes.

## Acceptance criteria

- With nothing configured, `LoginDisplay` renders exactly as on master.
- Each of the four placements, for each selector, signed in and signed out, renders where it says (bUnit).
- Theme turned on with no provider of the host's switches Radzen's theme to its dark version and back, and shows a theme
  applied later through `ThemeChanged`.
- A provider that can follow the system gets the three-way control; one that cannot gets the switch.
- Language turned on without a provider fails at startup with a message naming the call to make.
- The standalone components render wherever placed, whatever the placement setting.
- Every new text has a key in its catalogue's `All`; a throwing provider hides its control and logs.
- Clean `--no-incremental` build with no warnings; full suite passes; test count read.

## Done when

All of the above hold and the user has confirmed the feature is done.
