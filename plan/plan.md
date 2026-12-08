# Plan: a refused team action on the team menu is shown, not thrown (Tharga/Team#629)

Branch: `fix/629-team-menu-refusals`

## Steps

- [x] 1. `chore(deps): nuget update`: AngleSharp 1.11.0 -> 1.11.1, Anthropic 13.17.0 -> 13.18.0; full build and test
        Done in a14bc87. Build 0 errors (the 18 warnings #625 tracks); 19662 tests passed on net10.0 and net11.0.
- [x] 2. Failing rendered tests: Transfer, Leave and Delete refused -> error notification with the message, no escape,
        menu still there; successful transfer still notifies success; the prompt comes from the text entry
        `TeamActionsMenuRefusalTests` (11): 8 failed before the fix (three escapes, no `CancelButton`, untranslatable prompt).
- [x] 3. Fix `TeamActionsMenu.razor`: catch the three refusals, notify, refresh; new `TeamComponentText` entries;
        prompt through `TransferOwnershipPrompt`; shared `CancelButton` in the transfer dialog
        One `TryChangeAsync(refusedTitle, change)` in the menu; `Changed` is raised after a refusal too, so a concurrent
        change shows. `CancelButton` keeps `TeamComponentText.Cancel` as its label so hosts' translation still applies.
- [x] 4. XML remarks on `TeamServiceBase.TransferTeamOwnershipAsync` about how a host rule refuses
- [x] 5. Docs: README / `docs/` where they cover the team menu or a host's transfer override
        `implementation-guide.md`: "Leaving a team" (what the menu shows on a refusal) and the owner-rules note (a host's own
        transfer rule throws `InvalidOperationException`). No README covers the menu; no doc lists `TeamComponentText` keys.
- [~] 6. Close-out: NuGet re-check, archive `feature.md`, remove `plan/`, push, PR with `Closes #629`

## Decisions

- Scope widened from Transfer to Transfer, Leave and Delete (user, 2026-12-08): the same missing guard in the
  same menu.
- Package holds left in place, each recorded in its project file: net10.0 `Microsoft.*` / `System.*` /
  `Microsoft.Extensions.AI*` on 10.x, MailKit 4.18.2 (#469), `Microsoft.CodeAnalysis.CSharp` 4.8.0 (oldest
  supported compiler), Swashbuckle 10.3.1 on net10.0 (Microsoft.OpenApi 3 conflict), Serilog.AspNetCore 10.0.0 in
  the sample (.NET 10 application).

## Last session

2026-12-08: picked up #629 (assigned), steps 1-5 done in a14bc87, b59e96c and 8150e88; 19684 tests green on net10.0 and
net11.0. Next: push the branch for testing (needs approval), then on the user's word close out (step 6).

## README changes needed

None: no README covers the team menu. `docs/articles/implementation-guide.md` was updated in step 5.
