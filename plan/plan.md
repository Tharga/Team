# Plan: Gravatar per team (#643)

Branch: `feature/643-gravatar-per-team` (from `master` at the #641 merge, 4.19 unreleased).

## Steps

- [x] 1. **Package updates up front.** Re-checked for the #641 close-out the same day: only the 11.x line for net10.0
      references and the recorded holds. Nothing to apply.
- [x] 2. **Core.** `IconSettings.AllowTeamOverride`, `IconSubject.TeamKey`, `TeamIconSettings` (with `None`, `IsSet`),
      `ITeamIconSettingsStore`. Internal `TeamIconSettingsCache` (singleton, per-team entry re-read after its lifetime,
      a failed read keeps the last known or the host's, store read under `TeamAccess.Unchecked`) and
      `GravatarChoiceReader`; `GravatarIconSource` reads through it (an internal constructor; the public one ignores
      teams). 13 tests in `TeamGravatarTests`.
- [x] 3. **Service.** `ITeamIconSettingsService` (`GetAsync`/`SaveAsync`, `team:manage`), internal
      `TeamIconSettingsService` (refuses while the host does not allow it and an unknown style, blank style stored as
      null, a read goes to the store), internal `AuditingTeamIconSettingsServiceDecorator` (feature `teamiconsettings`,
      the existing Gravatar metadata keys, empty for "the host's"). Registered in `AddThargaIconSettings` as a team
      service behind the proxy, with the cache at the default lifetime. 14 tests in `TeamIconSettingsServiceTests`.
- [x] 4. **MongoDB.** `TeamIconSettingsEntity`, `ITeamIconSettingsCollection`/`TeamIconSettingsCollection` (unique on
      `TeamKey`, `ThargaTeamOptions.TeamIconSettingsCollectionName`), internal `MongoTeamIconSettingsStore` (update,
      insert, update again on a lost race; no choice deletes the document), internal
      `TeamIconSettingsPurgeParticipant`. 10 tests in `TeamIconSettingsStoreTests`.
- [~] 5. **Blazor.** `UserAvatar.TeamKey` and the call sites; `LoginDisplay` and the profile page follow the selected
      team; shared Gravatar style picker; `TeamIconSettingsView` with its text catalogue; a note on `IconSettingsView`;
      registration; sample.
- [ ] 6. **Docs and version note.** `icons.md`, README, `IIconSettingsStore` remarks, `build.yml` 4.19 note.
- [ ] 7. **Verify and close out.** Full suite, clean build, then push and PR on the user's word.

## Notes

## Last session

2026-12-11: picked up #643, design decided with the user, plan written.
