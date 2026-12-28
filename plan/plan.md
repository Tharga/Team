# Plan
- [x] Branch from master. No package updates: only the held 11.x versions
- [x] Sample: service, badge, releases page, About page, setting, example releases without a key
- [x] Guidelines and the sample's README
- [x] Check in the browser: badge, page, switch, link, and the second visit, with the example releases
- [x] Full tests, clean build, docs build, commit
- [ ] Review, then close: archive the plan, push, pull request

## Decisions
- A release is seen when the user opens the releases page, not at sign-in: otherwise the badge is gone before they looked.
- The mark and the setting are fields on the host's user record, so they go when the user is deleted.

## Last session
Done and checked, with the example releases rather than a real key. No library change, so a patch release. Next is the review.
