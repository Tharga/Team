# Plan: team pages with no resolved user (#605)

Branch: `fix/605-team-component-null-user` (from `master` at 96d3b80f)

## Steps

- [x] 1. NuGet update: SkiaSharp (+ Linux native assets) 4.159.0, HtmlSanitizer 11.0.75, Anthropic 13.17.0. Every major on
      offer is a documented hold (.NET 11 packages on net10.0, Roslyn 4.8 for the analyzer, MailKit 5 #469, Serilog.AspNetCore
      in the sample, Swashbuckle 11 on net10.0). Build green, 18,054 tests passed. Commit `fdc69ab6`.
- [x] 2. Failing tests first: `TeamViewContextNoUserTests` (new) and two `WithNoResolvedUser_*` render tests in
      `TeamMembersViewTests`, whose `Setup` gained `resolvesUser` and `seesAllTeams` (the latter also gives the oversight mock
      the teams). All six failed with the NullReferenceException from the issue.
- [x] 3. `TeamViewContext.IsCurrentUser(memberKey)` over `MemberHighlight.IsCurrentMember`, used by `IsMemberOf`,
      `HasAccessLevel` and `MyAccessLevel`. `MyAccessLevel`'s `User?.Key` had matched a key-less member with no user.
- [x] 4. Used in `TeamMembersView` (access level column, roles and scope-override guards, member actions, the current-member
      row marker) and `TeamActionsMenu` (transfer ownership). No direct read of the context's user is left. 56 tests in the
      two classes pass on net10.0 and net11.0.
- [x] 5. Full test suite: 18,069 of 18,072 passed. The three failures were load-related and pass alone on both targets:
      two bUnit waits cancelled for thread-pool starvation (`TeamEntryStepUpRenderTests.TheSelector_FollowsARefusalThatChanges_…`,
      `SupportAssistantLimitViewTests.ATeamLimitOfNone_…`) and `AnthropicChatClientFactoryTests.AnAddressThatCannotBeReached_IsSaidSo`,
      whose unreachable address timed out instead of being refused. None touches this change.
- [x] 6. Docs check: README and `docs/` have nothing on the crash or on a null user, and the fix adds no surface, so no article
      changes. `IUserService.GetCurrentUserAsync(principal)` had no XML docs at all; it now says `null` is a valid answer
      (the built-in store returns it for a sign-in with no identity it matches) and what the team components do with it.
- [ ] 7. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #605`.

## Notes

## Last session (2026-12-04)

Steps 1-6 done and pushed to `origin/fix/605-team-component-null-user` (`fdc69ab6` deps, `0efd6eaa` fix). Waiting on the
user to test from the branch. Next: step 7 close-out once the user says it is done. No PR yet.

## README / docs changes needed

None expected: internal behaviour only.
