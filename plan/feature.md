# Feature: contributors can follow the repository's rules (Tharga/Team#604)

## Goal
A contributor working from a fork, without the maintainer's private `$DOC_ROOT` folder, can follow the binding
rules: an agent session neither stops on the missing folder nor skips the rules silently.

## Decision (agreed 2026-12-08)
- **Contributor mode** instead of a hard stop: `.claude/CLAUDE.md` decides maintainer or contributor from the
  `origin` remote. `Tharga/Team` is the maintainer's checkout, and the `$DOC_ROOT` preflight applies as before.
  Anything else (a fork) works from the in-repo rules and says in the PR that the private references were not read.
- **`CONTRIBUTING.md`** at the root: the rules a pull request is reviewed against, extracted from the shared
  instructions and this project's overrides. GitHub links it for people; `.claude/CLAUDE.md` imports it for agents.
- The shared instructions stay the source. Where the two differ, the shared instructions win for the maintainer,
  who brings `CONTRIBUTING.md` up to date.
- Public repo: no internal product, customer or employer names in anything committed.

## Scope
- `CONTRIBUTING.md` (new).
- `.claude/CLAUDE.md`: the mode decision, contributor steps, the import.
- `.claude/mission.md`: External References marked maintainer-only.
- `README.md`: a Contributing link.

## Acceptance criteria
- A session in a fork reaches work without `$DOC_ROOT`, with the binding rules loaded, and says it is in
  contributor mode.
- A session in the maintainer's checkout behaves exactly as before.
- `CONTRIBUTING.md` claims only what is true of this repository (test libraries, guard tests, commands).
- No internal names.

## Done when
The PR is merged.
