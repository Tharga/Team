# Feature: Tharga.Team.Email on MailKit 5 (Tharga/Team#469)

## Goal
Lift the MailKit 4.18.2 hold: Tharga.Team.Email takes MailKit 5.0.0, with `MimeKit.Cryptography` 5.0.0 for DKIM.

## Background
MimeKit 5 ships no `MimeKit.dll` (the code is in `MimeKit.Core`, the cryptography in `MimeKit.Cryptography`). A host
whose other dependencies were built on MailKit or MimeKit 4 restores and builds green and then fails at run time
with `FileNotFoundException: MimeKit, Version=4.x`. That is why it was held. The user decided on 2026-12-09 to take
it now, released as its own minor so a host can stay on the minor before it.

## Facts checked
- MailKit 5.0.0 targets net10.0, net8.0, netstandard2.x, net4x; on net10.0 it depends on MimeKit.Core 5.0.0 and
  System.Formats.Asn1 10.0.0. No .NET 11 needed, no 11.x package on net10.0.
- No MailKit or MimeKit type is in Tharga.Team.Email's public API (`InboundMailReader`, `MailMessageFactory`,
  `BounceReader` and the DKIM types are internal). Hosts are affected only through the transitive dependency.
- Release notes read (MailKit and MimeKit 5.0.0). What applies here: DKIM moves from `IDkimPublicKeyLocator` to
  `IDnsResolver`, `VerifyAsync` returns a `DkimSignatureValidationResult`, DKIM needs `MimeKit.Cryptography`.
  `CryptographyModule.Initialize()` is only for parsing signed or encrypted MIME parts, which this code does not do.
- The port was done before and reverted by 0a6466c; it is reapplied by reversing that commit.

## Version
A consumer may have to act, so a minor: 4.17. 4.16.0 is released first (its gate is waiting), so a host that cannot
move its other mail dependencies yet can take 4.16 and stay there.

## Acceptance criteria
- MailKit 5.0.0 and MimeKit.Cryptography 5.0.0; the hold comment replaced by what a host must know.
- DKIM verification behaves as before; full suite passes on both targets; clean build has no warnings.
- `MAJOR_MINOR` 4.17 with its note; PR description has a **Breaking for hosts** section.
- Docs: wherever MailKit's version or the DKIM locator is described.

## Done when
The PR is merged.
