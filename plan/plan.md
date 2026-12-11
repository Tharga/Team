# Plan: theme and language entries in the user menu (#648)

Branch: `feature/648-user-menu-entries`

## Steps

- [x] 0. NuGet check at start: nothing to apply. Every listed update is held (net10.0 stays on 10.x, Roslyn for the
      analyzers, Swashbuckle and Serilog.AspNetCore with their csproj comments).
- [x] 1. Contracts, options and registration: `IUserThemeProvider`, `UserTheme`, `IUserLanguageProvider`,
      `UserLanguage`, `UserLanguageChoices`, `UserMenuOptions`, `AddUserThemeProvider<T>`,
      `AddUserLanguageProvider<T>`. Wiring tests. `UserMenuWiringTests` (5). Providers registered scoped with
      `AddScoped`, as `AddTextProvider` does; the forwarder carries the two new Type fields by itself.
- [x] 2. Text keys: `TeamMenuText.DarkMode`, `TeamMenuText.Language`, `UserLanguageDialogText` (FollowSite,
      FollowSiteNamed, Save); the dialog title reuses `TeamMenuText.Language`. Pinned lists and coverage updated.
- [x] 3. `LoginDisplay` theme entry: icon, label and a read-only `RadzenSwitch` in the item's template; a click on
      the item flips it through the provider. Entry values `tharga:user-theme` / `tharga:user-language`, matched
      after the host's hrefs so host precedence is unchanged. A provider that throws is logged and hides its entry.
- [x] 4. Language entry and `UserLanguageDialog`. Decision: the dialog reads the provider and applies the choice
      itself, closing with true when it changed something, so it needs no public result type and a host without
      `LoginDisplay` can open it from its own button. "Follow" is the empty-string radio value. Tests:
      `LoginDisplayUserMenuTests` (15), `UserLanguageDialogRenderTests` (10).
- [x] 5. Sample providers and registration. `SampleThemeProvider` over Radzen's `ThemeService` (material /
      material-dark), reading the theme cookie itself because the cookie service applies it a moment after the circuit
      starts. `SampleLanguageChoice` keeps the choice in local storage (site language Swedish, English on offer);
      `SampleMenuTextProvider` follows it, falling back to the site language where the browser cannot be reached;
      `SampleLanguageProvider` reloads the page after a change.
- [x] 6. Full suite, clean build without warnings, feature commit. The suite caught two things, both fixed:
      `LoginDisplay` injected Radzen's `DialogService`, which a host on `AddThargaTeamBlazor` alone does not have
      (now resolved lazily, and the language entry hides with a logged warning without it); and the dialog's confirm
      button must say OK (`UserLanguageDialogText.Ok`, not Save). 20,280 passed, 0 warnings.
- [x] 7. Docs: new "Theme and language in the profile menu" in the implementation guide (and the menu strings and
      component table there), a short section of the same name in the root README, the `LoginDisplay` entry in the
      Blazor README, and the 4.19 note in `build.yml` (4.19 is unreleased, so no version raise).
- [~] 8. Push the branch for testing (after approval). Close-out on the user's word.

## Notes

## Last session
