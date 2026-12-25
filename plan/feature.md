# An audit line stays one line

Type: `fix`. Branch: `fix/audit-log-line-breaks`. No GitHub issue; it answers code scanning alert 4 (`cs/log-forging`).

## Goal

The text audit log (`AuditStorageMode.Logger`, the default) writes what people type: team names, invited addresses, display
names. Nothing removes a line break on the way in, so a team named with one starts a new line in a plain text log, and that
line can look like an audit entry. One entry should always be one line.

## Scope

- `LoggerAuditLogger`: control characters and line separators in any text value are written as visible escapes (`\n`, `\u001B`).
- `AuditLogView`'s CSV export: a value with a lone carriage return is quoted, as one with a line feed already is.

## Not in scope

- What is stored. The database and the page keep the text as it was entered; the page encodes it.
- Refusing such names where they are entered: a separate decision, and the log has to hold whatever a host lets through.
- Formula-like values in the CSV export (`=...`): another question, reported to the owner.

## Acceptance criteria

- No text field and no metadata key or value can make an entry span two lines, for every character a reader treats as a line break.
- The original text can be read from the log: characters are shown, not dropped.
- Ordinary text, letters such as å and a backslash included, is written exactly as before.
- Structured values are the same as in the text.
- Code scanning alert 4 closes.

## Version

A patch, 4.26.1. No new public API.
