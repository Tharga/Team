# Plan: Tharga.Team.Email on MailKit 5 (Tharga/Team#469)

## Branches
- Team: `chore/469-mailkit-5`

## Steps
- [x] 1. NuGet update check: nothing to apply within a major; the holds stay except MailKit, which this lifts. No deps commit.
- [x] 2. Read the MailKit and MimeKit 5.0.0 release notes; check the package targets and the public API (see feature.md).
- [x] 3. Reapplied the port by reversing 0a6466c; it applied without conflicts. MailKit 5.0.0 and MimeKit.Cryptography 5.0.0; the hold comment replaced by what a host must know.
- [x] 4. Clean build: 0 warnings, 0 errors. Full suite: 19,726 passed (12 more: `SingleDomainKeyLocatorTests` is back). MimeKit.Cryptography on net10.0 brings System.Security.Cryptography.Pkcs 10.0.13, BouncyCastle 2.7.0 and MimeKit.Core; nothing from .NET 11.
- [x] 5. `MAJOR_MINOR` 4.17, with a note saying why it is raised before 4.16 is released. Docs: a *Moving to 4.17* section in the Email README and article, the dependency lists, the README graph. Verified the NU1605 claim with a throwaway host in the scratchpad: a direct MailKit 4.18.2 next to a package needing 5.0.0 fails the restore with "Warning As Error: Detected package downgrade". Full suite: 19,726 passed.
- [~] 6. Push for review; close-out on the user's word
