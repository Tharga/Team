# Plan: new public API is a minor version (Tharga/Team#628)

## Branches
- Team: `chore/628-minor-version-for-new-api`

## Steps
- [x] 1. NuGet update check - nothing to apply; every package still behind is a recorded hold (net10.0 Microsoft.*/System.* on 10.x, Microsoft.CodeAnalysis.CSharp 4.8.0, MailKit 4.18.2, Swashbuckle 10.3.1, Serilog.AspNetCore 10.0.0 in the sample). No deps commit.
- [x] 2. `build.yml`: new rule text, 4.15.3 note, 4.16 entry, `MAJOR_MINOR: '4.16'` - YAML parses; no 4.16.* tag exists locally or on origin, so the next master push computes 4.16.0. A minor not yet released is not raised again, so several PRs can share one.
- [x] 3. `.claude/mission.md`: two overrides - any new public API is a minor (overriding the shared "bump minor when compatibility is broken"), and interface additions go under **Breaking for implementers**, kept abstract as #628 asks.
- [x] 4. Docs: a Versioning section in `README.md` and `docs/index.md`; also corrected the docs front page's ".NET 8 / 9 / 10" to .NET 10 and .NET 11.
- [x] 5. Full test suite: 19,684 passed, 0 failed (net10.0 and net11.0).
- [~] 6. Push for review; close-out on the user's word (archive feature.md, remove plan/, PR closing #628)

## Notes
- No tests to write first: the change is CI configuration and documentation, no code.
