# Feature: a refused team action on the team menu is shown, not thrown (Tharga/Team#629)

## Goal

`TeamActionsMenu` awaits Transfer ownership, Leave team and Delete team without a catch, so when the service
refuses one of them the exception leaves the click handler and lands on the host's error boundary. A refusal is an
expected outcome (a concurrent change, the last administrator leaving, a host's own rule on transfer), so it is
shown as an error notification and the menu stays usable, the way Withdraw request in the same component already
works.

## Scope

- Transfer ownership, Leave team and Delete team in `TeamActionsMenu.razor` catch
  `UnauthorizedAccessException`, `InvalidOperationException` and `ArgumentException` (the set Withdraw request
  uses), notify with an action-specific title and the exception's message, and read the teams again so the menu
  reflects the team as it now is.
- New `TeamComponentText` entries: `CouldNotTransferOwnership`, `CouldNotLeaveTeam`, `CouldNotDeleteTeam`, and
  `TransferOwnershipPrompt` (`{0}` is the team's name) replacing the literal English prompt in the transfer dialog.
- The transfer dialog's hand-rolled Cancel becomes the shared `CancelButton` (shared instructions, *Dialogs and
  button order*).
- XML remarks on `TeamServiceBase.TransferTeamOwnershipAsync`: a host rule refuses by throwing
  `InvalidOperationException` with a message meant for the user; returning false yields the generic
  "the team changed meanwhile" message.

Out of scope: other components' handlers; any change to what the service refuses.

## Acceptance criteria

- A refused transfer, leave or delete shows an error notification carrying the refusal's message; no exception
  escapes the handler; the menu is still rendered and usable.
- A successful transfer still notifies success and raises `Changed`.
- The transfer prompt reads from `TeamComponentText.TransferOwnershipPrompt`, so a host can translate it.
- Full test suite green on net10.0 and net11.0.

## Done condition

PR merged into `master`, closing #629.
