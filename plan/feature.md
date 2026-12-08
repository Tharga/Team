# Feature: new public API is a minor version (Tharga/Team#628)

## Goal
A patch release is safe to take unattended: it carries fixes only, never new public API. Any new public API
raises the minor version, and a new member on a public interface is listed in the release notes under
**Breaking for implementers**, so an implementer knows what to add before taking the update.

## Background
4.15.3 added `RotateKeyRetiringPreviousAsync` and `SetPrefixAsync` to `ITeamMailboxService` (#563) as a patch.
A consumer's decorator stopped compiling (CS0535). The written rule in `build.yml` already counted "an
implementer must add them" as a reason to bump (3.25, 4.2), but was missed; and it said "purely additive API
is a patch", which #628 asks to change.

## Scope
- `build.yml`: rewrite the version rule (minor for any new public API; patch for fixes only), record the
  4.15.3 miss under 4.15, add the 4.16 entry, and set `MAJOR_MINOR` to `4.16` so the #629 fix (new
  `TeamComponentText` keys) ships as 4.16.0 instead of 4.15.5.
- `.claude/mission.md` Workflow Overrides: the PR description (release notes) names new public API and has a
  **Breaking for implementers** section when a public interface gains members; the version rule overrides the
  shared "bump minor when compatibility is broken".
- Consumer docs: what a patch and a minor mean, in `README.md` and `docs/index.md`.

## Out of scope
- An analyzer that detects public API changes automatically (PublicApiAnalyzers) - possible follow-up.
- Changing the shared instructions or other Toolkit repos - proposed to the user, not done here.
- Editing the published 4.15.3 release notes - outward-facing, asked separately.

## Acceptance criteria
- `MAJOR_MINOR` is `4.16`; the workflow computes 4.16.0 on the next master push (no 4.16.* tag exists).
- The rule comment says: patch = fixes only; minor = any new public API or anything a consumer must act on.
- mission.md tells the PR writer to list interface additions under **Breaking for implementers**.
- README and docs front page tell consumers what each version part means.
- Full test suite passes.

## Done when
The PR is merged and its release is 4.16.0.
