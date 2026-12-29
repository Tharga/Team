# Plan

- [x] Package updates: MailKit and MimeKit 5.2.1, Tharga.Blazor 3.2.0
- [x] Tests that fail
- [x] The four components and the dialogs. A tab the host adds to `SupportCasesView` is drawn by the view, directly in the row: one level deeper it rebuilt the row at every redraw, without end
- [x] README, articles, version 4.28. The sample needed no change: `/support?tab=queue` works now
- [x] Clean build without warnings, 22,178 tests pass, documentation builds, checked in Chrome
- [x] Commit

Last session: committed locally. Next: close out, push and open the pull request when approved.

For the pull request: `SupportAssistantAdminView.Tab` is gone (it was only filled from the address), and the tabs of
`SupportCasesView` no longer have a `data-tab` attribute.
