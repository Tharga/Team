# Feature: neutral names in doc comments and test data (#623)

## Goal

Doc comments and test data named the maintainer's other products and organisations, in 31 files and about 225
occurrences. Nine are shipped files: doc comments, which also ship in the XML doc files, a Razor comment and a CSS
comment that ships in the static assets. The user agreed the issue text and asked for the fix (2026-12-06).

## Scope

- Doc comments and code comments say what was reported, not who reported it, and keep the issue links.
- Test data uses neutral names: the two product names map onto `contoso` and `fabrikam`, the placeholders the repo's
  other tests already use, case for case and keeping each domain's ending, so two different domains stay different.
- A service name example in `AuditActor` becomes `report-worker`; one test name loses the reporter's name.
- Git history is left as it is. No guard test: it would have to list the names in the public repo.

## Acceptance criteria

- No tracked file names them (`git grep`, vendored `wwwroot/lib` aside, where none occur either).
- Full test suite passes; the solution builds with no warnings.

## Done when

The criteria above are met, the PR is merged, and #623 is closed through it.
