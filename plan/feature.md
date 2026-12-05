# Feature: a notice that someone else's entry answers were forgotten costs a circuit nothing (#575)

## Goal

`TeamRevalidatingAuthenticationStateProvider.OnEntryInvalidated` looks up its circuit's user
(`IUserService.GetCurrentUserAsync`) before it compares the invalidated user key with its own. Each
`ITeamEntryNotifier` notice therefore costs one user lookup per open circuit on the instance, though only the
named person's circuits act on it. With an uncached user store that is a database read per circuit per notice.
A host relaying notices between instances multiplies it, and a relay that a browser carries could be replayed by
a signed-in user to multiply it further.

The circuit remembers its user key once it has looked it up, and compares that before any lookup: a notice for
someone else costs nothing.

## Scope

- The circuit remembers the key **together with the principal it was looked up for**. A different principal (the
  circuit was handed a user again on reconnect or resume) is looked up afresh, so a remembered key can never
  answer for another person.
- When the library itself replaces the principal after refreshing the claims (the notice path and the interval
  loop), the key carries over: the refresh is the same person with new team claims.
- A lookup that finds no user, has no key or fails is not remembered; the next notice looks up again.
- A notice for the circuit's own user behaves as today: the claims are refreshed at once.

## Not in scope

- #568 (forget the answers for a whole team, or for everyone). It changes the same handler and comes next, on top
  of this.
- The interval loop's own user lookup (disabled check); it runs once per interval per circuit by design.

## Acceptance criteria

- After the first notice, notices for other users make no user lookup in the circuit.
- A notice for the circuit's own user still refreshes its claims, and the key survives that refresh.
- A new principal is looked up again; a lookup that found nobody is retried on the next notice.
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #575 is closed through it.
