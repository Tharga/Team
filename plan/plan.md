# Plan: ScopeView roles as a searchable drop-down when they do not fit (Tharga/Team#632)

## Branches
- Team: `feature/632-role-dropdown`

## Steps
- [x] 1. NuGet update: runtime packages 10.0.15 -> 10.0.16 (net10.0) and 11.0.0 -> 11.0.1 (net11.0), Microsoft.Extensions.AI 11.0.1 -> 11.1.0 (net11.0), all in Directory.Build.props. Build OK, 19,684 tests pass. Committed as `chore(deps): nuget update`. Still held: net10.0 Microsoft.* on 10.x, Microsoft.CodeAnalysis.CSharp 4.8.0, MailKit 4.18.2, Swashbuckle 10.3.1 on net10.0, Serilog.AspNetCore 10.0.0 in the sample.
- [x] 2. Tests first: `ScopeViewRoleSelectorTests` (14). With the enum and parameter in place but no drop-down, the 5 tests needing it failed; the rule and bar tests passed.
- [x] 3. `RoleSelectorLayout` (public), `RoleChoice` and `RoleSelectorPresentation` (internal) in Features/Scopes; `ScopeView.RoleSelector`; the drop-down and the bar both draw from `_roleChoices`. Auto: names' length + 4 per button, a drop-down above 80. All 14 pass, including typing into the real search: Radzen reads the box through `Radzen.getInputValue` on a key press, which the test answers; "ACCOUNT" finds the role shown as "Accountant", and the hidden identifier finds nothing.
- [x] 4. Full suite: 19,714 passed, 0 failed. Clean build: only the 18 warnings #633 removes on master; nothing new.
- [x] 5. Docs: `RoleSelector` in Tharga.Team.Blazor/README.md and the implementation guide's ScopeView tip; "role bar" wording updated where it is consumer-facing (README, guide, XML docs on `ScopeReference` and `ScopeView`). Version: 4.16.0 not released yet, so no bump; the 4.16 note in build.yml now names `ScopeView.RoleSelector`. If 4.16.0 is approved before this merges, raise to 4.17 in this PR.
- [~] 6. Push for review; close-out on the user's word
