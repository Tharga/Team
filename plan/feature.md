# Feature: Gravatar per team (#643)

## Goal

A host serving many independent teams lets each team decide whether its members' avatars come from Gravatar, and in
which style, because sending a hash of each member's address to Gravatar is a privacy choice a team may want to make
itself. The host's own setting stays the default, and the host decides whether teams may choose at all.

## Scope

- **Host switch.** `IconSettings.AllowTeamOverride`, default `false`, set in startup code only: not stored, not on
  `IconSettingsView`. Off means every avatar follows the host setting, whatever a team saved.
- **A team's choice.** `TeamIconSettings { bool? GravatarEnabled; string GravatarStyle }`: `null` means "the host's".
  - Kept in its own per-team store, `ITeamIconSettingsStore` (a new port), with the MongoDB implementation in its own
    collection, removed when the team is purged. No existing interface changes.
  - Read and changed through a new gated, team-bound `ITeamIconSettingsService`, requiring `team:manage` on the team,
    and audited like the host setting (what was saved, against the team).
- **Resolution.** `IconSubject.TeamKey` names the team an avatar is shown for. `GravatarIconSource` applies that team's
  choice when the host allows it, and the host setting otherwise. A team's choice is cached in memory, re-read after
  the same interval as the host setting (`IconSettingsRefreshInterval`), and replaced at once on the instance that
  saved it.
- **Where a team applies.**
  - A team's member list: that team (`TeamMembersView`, the members grid in `TeamsListView`).
  - Your own avatar: the selected team (the profile menu in `LoginDisplay`, and the Gravatar note on the profile page).
  - Lists across teams (the users admin list, support views): the host setting.
- **Blazor.** `TeamIconSettingsView`, a card a host places on its team page, for the selected team or a given one. It
  renders nothing when the host does not allow team choices. The style picker with previews is shared with
  `IconSettingsView`. The help text says that turning Gravatar on sends a hash of each member's address to Gravatar.
- **Sample** allows team choices and shows the card on the team page.

## Decisions

- **Own per-team store** (decided 2026-12-11), not a field on the team record, so hosts with their own team store keep
  compiling. The issue's "a default that returns no override" is not allowed for interface members here.
- **The selected team for your own avatar** (decided 2026-12-11); the host setting for lists across teams.
- **The host switch is code only** (decided 2026-12-11): it follows the host's privacy terms and changes with a
  release, not at runtime.
- `team:manage` authorizes the change: it is reversible presentation config, like renaming the team or setting its
  icon.
- 4.19 has not been released (latest tag 4.18.0), so it is not raised again; the 4.19 note in `build.yml` gains this.
  New public API only, nothing for an implementer to add.

## Done when

Implemented and tested, full suite green on net10.0 and net11.0, clean build without warnings, docs (`icons.md`,
README) updated, and the pull request closes #643.
