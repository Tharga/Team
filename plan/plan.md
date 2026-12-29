# Plan
- [x] Packages: HtmlSanitizer 11.0.113, all tests pass
- [x] Failing tests: 11 failed on the old behaviour
- [x] The change. Probes do not share the reader's streak: a probe that works would reset it while the reader still fails. The support poller asks the internal `MailFetchResult.IsBlip`, so a host's own mail client is logged as before
- [x] Docs: team-email, support-cases
- [x] Clean build without warnings, 22,190 tests, docs build
- [ ] Close-out, push, pull request

## Last session
2026-12-29: built and committed locally. Next: close-out once approved. No README change needed.
