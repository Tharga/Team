# Feature: a team's own mail address prefix (#563, part 1)

## Goal

`TeamMailboxOptions.Prefix` is one prefix for every team. A team may want its address to read as its own:
`{teamprefix}-{key}@domain`, e.g. `northschool-8fjgthitwne3@example.app`. The key stays the unguessable part, and
routing still goes by the key. Part 2 of #563 (retire the previous address at once) is the next PR.

## Scope

- **Opt-in for the host**: `TeamMailboxOptions.AllowTeamPrefix` (default `false`). A word a team picks appears on the
  host's own domain, so the host decides whether teams may do that. Off, nothing changes: no prefix is made, read or
  offered.
- **Making**: a team with its own prefix gets `{teamprefix}-{key}{Suffix}[+{itemKey}]@{domain}`: its prefix and a
  hyphen in place of the host's `Prefix`; the host's `Suffix` stays. Every address the service returns (primary,
  secondary, item addresses) uses it.
- **The shape**: lowercase letters, digits and inner hyphens (`^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$`), at most 32
  characters and short enough that the local part stays within 64 (`prefix + 1 + KeyLength + Suffix`). Input is
  trimmed and lowercased; empty clears it (back to the host's prefix). One public helper, `TeamMailPrefix`, in the core
  package, so the service and the view check the same thing.
- **Reading**: with `AllowTeamPrefix` on, `TeamMailAddress.Parse` reads `{anything}-{key}{suffix}` after the configured
  and accepted formats fail (the configured suffix, then each accepted format's). The key is letters and digits, so the
  last hyphen separates it. **Routing goes by the key**: changing a prefix strands nothing, and the old address works
  for as long as the key does; a team that wants an old address gone rotates.
- **Routing**: an address read through a team prefix whose key is unknown is not taken as ours: the envelope's next
  address gets its chance, as for any address that is not ours. A retired key read that way still goes to the
  postmaster as retired.
- **Storage**: `ITeamMailKeyStore.GetPrefixAsync` / `SetPrefixAsync`, with default implementations (no prefix;
  setting one is not supported) so a host's own store keeps compiling. MongoDB keeps it on the team's key document
  (`TeamMailKeysEntity.Prefix`), written without touching the keys or their revision.
- **Service**: `ITeamMailboxService.SetPrefixAsync(teamKey, prefix)` under `mailbox:manage`, audited as a change. It
  issues the team's first key when it has none, refuses when the host has not allowed prefixes, and refuses a prefix
  of the wrong shape. `TeamMailAddresses` gains `Prefix` (the team's own, or null) and `PrefixMaxLength` (0 when the
  host does not allow them).
- **View**: `TeamMailAddressView` shows the team's prefix with *Change prefix* (when allowed and `AllowChange`),
  opening a small dialog: the prefix, what it may hold, and that addresses with the previous prefix keep working.
- Docs: `team-email.md` (*A team's own prefix*, the scope table), the Email README.

## Not in scope

- Part 2: retiring the previous address at once (the next PR on #563).
- A team suffix, or reserved words; the host's switch is the control.
- Tracking previous prefixes: routing by key makes it unnecessary.
- The internal product names in existing test data (a separate clean-up).

## Acceptance criteria

- With `AllowTeamPrefix` on, a team's prefix shapes every address the service returns, and mail to any
  `{prefix}-{key}` address of a live key reaches the team; an unknown key read that way leaves the next address to
  decide.
- With it off, nothing is made, read or offered differently from today.
- The prefix is validated the same in the service and the view; setting one is audited and needs `mailbox:manage`.
- MongoDB keeps the prefix without disturbing a rotation.
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged (with `Refs #563`; part 2's PR closes it).
