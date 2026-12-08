# Plan: contributors can follow the repository's rules (Tharga/Team#604)

## Branches
- Team: `docs/604-contributor-mode`

## Steps
- [x] 1. NuGet update check: nothing to apply within a major; only the recorded holds are behind. No deps commit.
- [x] 2. `CONTRIBUTING.md`: before you start, build and test, code (with authorization, persistence, Blazor), dependencies, commits and PRs, working with an agent. Checked against the repo: xunit `Assert` (no assertion library), NSubstitute in 12 test projects and Moq in Tharga.Team.Blazor.Tests, and the guard tests it names exist (`DialogButtonOrderTests`, `ComponentInjectionArchitectureTests`, `TextCatalogueAllTests`, `TextCoverageTests`).
- [x] 3. `.claude/CLAUDE.md`: a *Maintainer or contributor* section decided from `origin` (`Tharga/Team` is the maintainer), the contributor steps, `@../CONTRIBUTING.md` imported for both, and step 2 marked maintainer-only. The shared instructions win for the maintainer, who updates `CONTRIBUTING.md` in the same change. `.claude/settings.json` needs nothing private.
- [x] 4. `.claude/mission.md`: External References marked as the maintainer's private notes. `README.md`: a Contributing link.
- [x] 5. No internal names in anything added. Full suite: 19,714 passed, 0 failed.
- [~] 6. Push for review; close-out on the user's word

## Notes
- No tests to write first: documentation and agent instructions only.
