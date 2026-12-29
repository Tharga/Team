# A mailbox read that the next poll recovers from is not a warning (#696)

## Goal
A timeout or dropped connection that the next poll recovers from writes nothing at Information or above, while an outage is as loud as before.

## Scope
- `MailReadHealth`: a transient failure is Debug until the third in a row, then a Warning, then an Error at the fifth and every thirtieth after it.
- A recovery is Information only when the streak was logged as a Warning or an Error.
- `SupportMailPoller` keeps its own row at Debug for as long as the client does.
- A team's own mailbox: a transient failure warns from the third in a row, then every thirtieth. Never an Error, as before.
- Health probes and connection tests, read and send: Debug, since the result says what is wrong.

## Acceptance
- A single timeout followed by a good poll writes nothing at Information or above.
- Three in a row write a Warning with the exception; five write an Error.
- A failed probe writes no Warning, and its result still says the mailbox is unreachable.
- A refused sign-in and an unexpected failure are logged as before.
