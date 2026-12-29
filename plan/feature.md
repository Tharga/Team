# tabs-in-address

Issue: Tharga/Team#694. Branch: `feature/694-tabs-in-address`. Version 4.28.

## Goal

`UsersView`, `AuditLogView`, `SupportCasesView` and `SupportAssistantAdminView` keep the open tab in the address, with
`AddressTabs` from Tharga.Blazor 3.2.

## Scope

- On by default, as `?tab=`. `TabQueryParameter` gives another name, and empty leaves the address alone.
- A page that sets `SelectedTab` or `Tab`, or listens to their changes, keeps the tab itself: the view leaves the address alone.
- The toolkit's own audit log dialogs leave the address alone.
- Links that work today keep working, such as `?tab=configuration`.
- The sample's `/support?tab=queue` works.

## Done when

- Each component has tests, and the guidelines say that these components do it.
