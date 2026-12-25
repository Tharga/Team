# Plan

- [x] 1. Failing tests: the log line and the CSV row
  - A renamed team, seven fields and eleven characters failed before the fix, and a lone carriage return in the CSV.
  - Compared ordinally: xunit's default is by culture, which ignores a null or escape character and finds it everywhere.
- [x] 2. `LogText.OnOneLine` in `LoggerAuditLogger`; quote a carriage return in the CSV
  - Shown as an escape rather than dropped: an audit log should keep what was typed.
- [x] 3. Docs: one line on how the text log writes such characters
- [x] 4. Break each rule once and see a test fail; clean build; full suite on both frameworks
  - Without the fix 78 fail, with the characters narrowed 56, with the CSV rule narrowed 3. 0 warnings. 10,955 tests on each framework.
- [~] 5. Draft the reasons for dismissing alerts 1, 3 and 5, for the owner to approve

## Drafted dismissals (nothing sent)

- **Alert 1**, won't fix: By design. An audit log records who did what, so it names the caller and, for an invitation, the invited address. Where it is written and how long it is kept is the host's choice.
- **Alert 3**, false positive: The address written is the host's own configured override, used when mail is redirected outside production. The customer's address is deliberately not logged.
- **Alert 5**, false positive: byEmail holds the name of a method, GetByInvitedEMailAsync, not an address. The message tells a host which method its repository has not implemented.

## Last session

Implementation complete, committed locally. Next: the owner's go-ahead to push and open the pull request, and to dismiss the
three alerts. Check on the pull request that alert 4 is gone.
