# Plan: theme and language, in the title bar or the user menu

Feature scope in `plan/feature.md`. Issue: [Tharga/Team#648](https://github.com/Tharga/Team/issues/648), PR #650.

## Package updates first

`dotnet outdated` on 2026-12-12, within the current majors: `Microsoft.Identity.Web` 4.18.0 → 4.19.0, already taken on
master by #649's `chore(deps): nuget update`, which this branch contains. Only `Microsoft.CodeAnalysis.CSharp` 4.8.0 in
the analyzer is behind, held on purpose. No dependency commit.

## Steps

- [x] **1. Package check.** Nothing to take.
- [x] **2. Options, tests first.** `PreferencePlacement` (`Hidden`, `TitleBar`, `UserMenu`, `UserMenuOrTitleBar`),
  `PreferenceMenuPosition`, `o.Blazor.Preferences` replacing `o.Blazor.UserMenu`; default `UserMenuOrTitleBar` for both
  (the user's call). No startup validation: the language shows nothing without a provider, at any placement.
- [x] **3. Theme, tests first.** `UserTheme.System`, `IUserThemeProvider.CanFollowSystem`, `GetAsync` returning
  `UserTheme?` (null = nothing to switch). Built-in `RadzenUserThemeProvider` (internal, TryAdd) with Radzen's own
  light/dark pairs; `ThemeChoice` follows `ThemeService.ThemeChanged`. `UserThemeSelector` for the title bar; the menu
  entry is the switch, or a three-way cycle naming the theme when the provider can follow the system.
- [x] **4. Language, tests first.** `UserLanguageSelector` (current name, opens `UserLanguageDialog`) over a shared
  `LanguageChoice`; the provider docs say the visitor, signed in or not.
- [x] **5. `LoginDisplay`, tests first.** Title-bar selectors in both states, before the avatar or the Login button;
  menu entries when signed in. `ShowTheme` / `ShowLanguage` dropped: the placement covers them.
- [x] **6. Texts.** `UserThemeText` (theme, light, dark, follow the system, "Theme: {0}"); Swedish in the sample.
  The types moved to `Features/Preferences`. 276 tests in the affected classes pass on both frameworks.
- [x] **7. Sample and docs.** Sample: its own theme provider removed (the built-in one covers it), Swedish for the new
  texts, the language provider described as serving visitors signed in or not. Implementation guide section rewritten as
  "Theme and language selectors" (placements table, custom providers, selectors of your own), component table, root and
  Blazor READMEs, the 4.19 note in `build.yml`.
- [~] **8. Close-out.** `--no-incremental` build: 0 warnings, 0 errors. Full suite: 20,434 passed, 0 failed, 0 skipped.
  `dotnet outdated`: only the held analyzer package. PR #650 description drafted; waiting for the user before pushing.

## Last session

2026-12-12: read PR #650, agreed the placements and the customisation route with the user (default "user menu or title
bar"), built and tested it on #650's branch, committed locally. Next: the user's word on the PR description and the
push; then the close-out commit (remove `plan/`, archive `feature.md`).
