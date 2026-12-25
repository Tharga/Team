# Plan: team-mailbox-reading (#674, part 2 of 3)

- [x] 0. The fake mail server's shutdown race, which failed a run on `master`: it stopped listening before its accept loop had ended
- [x] 1. Contracts: provider, server, state, state store, route reason, status
- [x] 2. `MailClient`: received since, partial reads, size limits, failure kind, quieter for a team
- [x] 3. Receiving for a known team
- [x] 4. The poller and its registration
- [x] 5. Status service and purge
- [x] 6. MongoDB state store
- [x] 7. Docs, version note
- [x] 8. A team mailbox in the sample, connected from user secrets, with a page for its mail, its status and a settings test
- [~] 9. Full suite (21,432 passed) and clean build (no warnings) done; push for testing

## Decisions made on the way

- **A poller of its own**, apart from the catch-all's, which is unchanged.
- **`+item` only from the mailbox's own addresses** (user name, `FromAddress`, `SendAs`), not from its domain as first planned: at a
  public mail provider everybody shares the domain.
- **The server is not trusted**: one read is bounded in time (2 minutes), in memory (25 MB, at least one mail) and per mail
  (100 MB, by what is really sent). What was read before a limit is kept, so a large mailbox moves on.
- **`MailConnectionKind` moved to `Tharga.Team`** with its namespace and a type forward: the MongoDB package stores it and does not
  reference the mail package.
- **The status is behind `mailbox:read`**, the tests stay behind `mailbox:manage`.
- **The stored mailbox key is a hash**, since the user name is often a person's address. The log does not name the user either.
- **Version**: noted under 4.24, which is not released. If it is released first, this needs 4.25, and `GetReadStatusAsync` is
  then breaking for implementers of `ITeamMailServerService`.

## Not verified

Signing in and reading over TLS on a real mail server: the tests read over the IMAP protocol from a local server without TLS, and
refuse one without TLS on the guarded path.

## Last session

Steps 0 to 8 done and the branch pushed for testing. The sample was run against a server that does not exist: it picked the
mailbox up without a restart and recorded why it failed. Next: the user tries it on a real mailbox, then the pull request ("Part of #674"). Part 3 (sending and the frame) after that.
