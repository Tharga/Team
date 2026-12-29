# UI guidelines — arranging the pages of an application

How to arrange an application on Tharga.Team, so that applications built on it look and work alike. The
[Implementation guide](implementation-guide.md) says how to register and place each component. This article says which
pages to make, what goes in the menu, and how the parts of a page behave.

The [sample application](https://github.com/Tharga/Team/tree/master/Tharga.Team.Sample) follows it, and the code below
is the sample's.

## In short

1. [One page per subject](#one-page-per-subject), with tabs for its parts.
2. [A tab has an address](#a-tab-has-an-address).
3. [Old addresses redirect](#old-addresses-redirect).
4. [A link that leaves the application looks like it](#a-link-that-leaves-the-application-looks-like-it).
5. [Text to copy is a block of its own](#text-to-copy-is-a-block-of-its-own), with a copy button.
6. [Instructions are filled in](#instructions-are-filled-in), and never ask for a key.
7. [What the user may not use is not shown](#what-the-user-may-not-use-is-not-shown).
8. [Quilt4Net has a page under Developer](#quilt4net-under-developer), to watch and control the application from.
9. [Tell users what is new](#tell-users-what-is-new), with a badge they can turn off.

## The menu

Group the pages by whom they concern. A section that holds nothing the user may open is not shown.

| Section | For | Pages |
|---|---|---|
| My account | The user | Profile, invitations |
| Team | Members of the selected team | Team, roles, scopes, [API](#example-the-api-page), team audit |
| Support | Everyone signed in | Support cases, contact form |
| System | System administrators | Users, support desk, system audit, system API keys, icon settings |
| Developer | The `Developer` role | [Quilt4Net](#quilt4net-under-developer) |

**About** is the last item in the menu, outside the sections: the version, and [what is new](#tell-users-what-is-new).

The application's own subjects come first, above these. Small applications can merge **System** and **Developer**.

`TeamSelector` and `LoginDisplay` belong in the title bar, not in the menu. The profile menu in `LoginDisplay` links to
the profile and team pages; see
[Where the profile menu navigates](implementation-guide.md#where-the-profile-menu-navigates) if yours have other addresses.

### Whole pages and parts

Some components fill a page. Others are made to be placed in one.

| Whole page | Shows |
|---|---|
| `TeamComponent` | The team, its members and invitations |
| `UsersView` | Every user and team, in tabs of its own |
| `AuditLogView` | The audit log, in tabs of its own |
| `SupportCasesView` | The user's support cases, in tabs of its own |
| `UserProfileView` | The user's profile |
| `ApiView` | [Calling the application from code](#example-the-api-page), in tabs of its own |
| `SystemApiKeyView` | Keys that belong to no team |

| Part | Place it |
|---|---|
| `ApiKeyView`, `ApiRestView`, `ApiMcpView` | In a tab on the [API page](#example-the-api-page) |
| `ApiCopyBlock` | Wherever there is [text to copy](#text-to-copy-is-a-block-of-its-own) |
| `ScopeView`, `TenantRoleManager` | In a tab or a page about the team's access |
| `TeamIconSettingsView`, `UserNoticeTeamDefaultsView` | Below `TeamComponent` |
| `UserMailPreferencesView`, `UserNoticePreferencesView` | Below `UserProfileView` |
| `TeamSelector`, `LoginDisplay`, `TeamNotificationMenu` | In the title bar |

Do not put a component that has tabs of its own inside another tab. Two rows of tabs are hard to follow.

## One page per subject

The menu names subjects, not components. A page that holds only a few links, or only one small component, is usually a
tab on the page about its subject.

A page has no heading that repeats its name, since the menu and the breadcrumb already say where the user is. Keep
`<PageTitle>`: it names the browser tab.

## A tab has an address

Keep the selected tab in the query, such as `/api?tab=mcp`. A tab can then be linked to, and survives a reload.
[`AddressTabs`](https://blazor.tharga.net/articles/tabs.html), from Tharga.Blazor, does this:

```razor
@page "/api"
@using Tharga.Blazor.Features.Tabs

<AddressTabs>
    <AddressTab Name="keys" Text="Keys" Icon="key" Visible="@_canManageKeys">...</AddressTab>
    <AddressTab Name="rest" Text="REST" Icon="terminal">...</AddressTab>
    <AddressTab Name="mcp" Text="MCP" Icon="smart_toy">...</AddressTab>
</AddressTabs>
```

- **Back leaves the page** rather than stepping through its tabs, since a change of tab replaces the history entry.
- **The first tab is left out**, so the page has one address: `/api`.
- **An unknown name opens the first tab.** That covers an old link, and a tab the user may not see.
- **Tabs can come and go**, for example with the selected team. The one the user chose stays open.

Show the row once you know which tabs the user may see. Otherwise the second tab is open for a moment before the first
one appears.

**The components with tabs of their own do this already**: `UsersView`, `AuditLogView`, `SupportCasesView`,
`SupportAssistantAdminView` and `ApiView`. The first four have a parameter for where that does not fit:

| Where | Set |
|---|---|
| On a page that uses `?tab=` for something else | `TabQueryParameter="view"`, or another name |
| In a dialog, which must leave the address of the page behind it alone | `TabQueryParameter=""` |

Tharga.Blazor comes with Tharga.Team.Blazor. Keep `Name` when the text changes or is translated, since links hold it.

## Old addresses redirect

When a page moves into another, its old address leads to the page or tab that took over. People have it bookmarked, and
mail links to it.

```razor
@page "/api-keys"
@inject NavigationManager Navigation

@code {
    protected override void OnInitialized() => Navigation.NavigateTo("api", replace: true);
}
```

Use a page rather than an endpoint, so that a link inside the application is redirected as well.

**Every level of an address needs a page.** The breadcrumb makes a link of each one, so with a page at
`/developer/quilt4net`, `/developer` must lead somewhere too. Redirect it to the section's first page.

## A link that leaves the application looks like it

Give it the `open_in_new` icon, open it in a new tab, and say in one line what is behind it. Swagger counts: it is on the
same address, but the menu and the selected team are gone.

```razor
<RadzenStack Gap="0">
    <RadzenLink Path="swagger" Text="Swagger" Icon="open_in_new" Target="_blank" rel="noopener" />
    <RadzenText TextStyle="TextStyle.Caption" class="rz-m-0">Every operation, which you can try with a key.</RadzenText>
</RadzenStack>
```

## Text to copy is a block of its own

Give a command, a prompt or a piece of configuration its own block with a copy button, and say what happened.
`ApiCopyBlock` does this:

```razor
<ApiCopyBlock Text="@_command" />
```

The browser may refuse: there is no clipboard outside a secure page, and a user can deny the permission. `ApiCopyBlock`
then tells the user to copy the text themselves. If you make a copy button of your own, catch the `JSException`, or it ends
the Blazor circuit.

## Instructions are filled in

Instructions can be used as they stand:

- **The address is the application's own**, from `NavigationManager.BaseUri`, so it is right in every environment.
- **The team is named**, so that someone with several teams sees which one the instructions are for.
- **The key is not there.** Name the environment variable it is kept in. Never ask the user to paste a key into the page,
  a prompt or a file, and tell an agent not to ask for it either.

`ApiRestView` and `ApiMcpView` do this for the REST API and the MCP server.

## What the user may not use is not shown

Leave it out of the menu and out of the tabs, rather than showing it and refusing. For a scope on the selected team, ask
`TeamScopeGate`:

```csharp
var user = (await AuthenticationState).User;
var keys = _team != null && TeamScopeGate.HasTeamScope(user, ApiKeyScopes.Manage, _team.Key);
```

For a role, use `AuthorizeView` in the menu and `[Authorize]` on the page:

```razor
<AuthorizeView Roles="@Tharga.Team.Blazor.Framework.Roles.Developer">
    <Authorized>
        ...
    </Authorized>
</AuthorizeView>
```

**Hiding is not protection.** The page needs its own `[Authorize]`, and the services check the scope whatever the page
shows.

## Example: the API page

Everything about calling the application from code is one menu item, `/api`. `ApiView` is the whole page:

```razor
@page "/api"
@attribute [Authorize]
@using Microsoft.AspNetCore.Authorization
@using Tharga.Team.Blazor.Features.Api

<PageTitle>API</PageTitle>

<ApiView />
```

| Tab | Holds | Shown when |
|---|---|---|
| Keys | `ApiKeyView`: the team's API keys | The application has API keys, and the user holds `apikey:manage` on the team |
| REST | `ApiRestView`: how a call is authenticated, a command to copy, and links to Swagger and the OpenAPI document | `AddThargaControllers` is registered |
| MCP | `ApiMcpView`: a prompt to paste to an agent, the configuration to add by hand, and the tools the server offers | `AddTeam` of Tharga.Team.Mcp is registered |

**Turn a tab on or off** with `ShowKeys`, `ShowRest` and `ShowMcp`. A tab that is off is shown to nobody. Turn one on when
the toolkit can't tell that you have it, such as a REST API with controllers of your own. Keys still needs
`apikey:manage`, whatever you set.

```razor
<ApiView ShowRest="true" ShowMcp="false" />
```

**Put your own content in a tab** with `Keys`, `Rest` and `Mcp`. It replaces what the tab holds, so put the part there too,
with the settings you want:

```razor
<ApiView>
    <Keys><ApiKeyView ShowRoles="true" ShowAuditLogButton="true" /></Keys>
    <Rest>
        <ApiRestView KeyVariable="ACME_API_KEY" ExampleRequest="api/case?take=5" ExampleDescription="This reads the team's five latest cases:">
            <RadzenLink Path="scalar" Text="Scalar" Icon="open_in_new" Target="_blank" rel="noopener" />
        </ApiRestView>
    </Rest>
    <Mcp><ApiMcpView KeyVariable="ACME_API_KEY" ServerName="acme" KeysPath="api" /></Mcp>
</ApiView>
```

**Or place the parts yourself**, on pages of your own. Each works without `ApiView`, and shows the same thing:

```razor
<ApiMcpView KeysPath="api-keys" />
```

Check `apikey:manage` before you show `ApiKeyView` in a tab, as [above](#what-the-user-may-not-use-is-not-shown).

Names you don't set come from the application's title: "My Site" gives the server `my-site` and the variable
`MY_SITE_API_KEY`. The implementation guide lists
[every parameter](implementation-guide.md#component-parameter-reference).

> [!WARNING]
> **A page at `/api` shares its path with the controllers**, since routing ignores case. If your rate limiting or error
> handling treats API calls differently, count only the paths *below* `/api`. Otherwise the page itself is answered with
> JSON errors.

```csharp
static bool IsApiCall(PathString path)
    => path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase, out var rest) && rest.HasValue && rest != "/";
```

## Quilt4Net under Developer

An application that uses [Quilt4Net](https://quilt4net.com) has one page for it, under **Developer** in the menu. There a
developer sees whether the application is connected and what it reports, and changes its content and configuration,
without leaving it.

`Quilt4NetPanel`, from the package
[Quilt4Net.Toolkit.Blazor](https://www.nuget.org/packages/Quilt4Net.Toolkit.Blazor), is the whole page:

```razor
@page "/developer/quilt4net"
@attribute [Authorize(Roles = Tharga.Team.Blazor.Framework.Roles.Developer)]
@using Microsoft.AspNetCore.Authorization
@using Quilt4Net.Toolkit.Blazor.Features.Panel
@inject NavigationManager Navigation

<PageTitle>Quilt4Net</PageTitle>

<Quilt4NetPanel SelectedTab="@Selected" SelectedTabChanged="@Select" />

@code {
    [SupplyParameterFromQuery(Name = "tab")] private string Tab { get; set; }

    private Quilt4NetPanelTabs Selected => Enum.TryParse<Quilt4NetPanelTabs>(Tab, true, out var tab) ? tab : Quilt4NetPanelTabs.Connection;

    private void Select(Quilt4NetPanelTabs tab)
        => Navigation.NavigateTo(Navigation.GetUriWithQueryParameter("tab", tab == Quilt4NetPanelTabs.Connection ? null : tab.ToString().ToLowerInvariant()), replace: true);
}
```

**Each tab has an address**, such as `/developer/quilt4net?tab=heartbeat`, as [every tab does](#a-tab-has-an-address). The
panel reports which tab the user chose and leaves the address to the page. The page must be interactive, not only the
panel. Quilt4Net.Toolkit.Blazor 1.0.39 or later is needed.

**The role is needed.** The panel can change content and send notifications, and leaves it to the application to decide
who may open it.

Each tab appears when the application registers its feature:

| Tab | Registered with |
|---|---|
| Connection | Always shown |
| Content | `AddQuilt4NetBlazorContent` |
| Configuration | `AddQuilt4NetRemoteConfiguration` |
| Heartbeat | `AddQuilt4NetHeartbeatReporting` |
| Send notification | `AddQuilt4NetNotifications` |
| Health | `AddQuilt4NetHealth`, from the package Quilt4Net.Toolkit.Health |
| Release notes | `AddQuilt4NetBlazorContent` |

A tab also stays hidden while its area is off for the team in Quilt4Net, or when the key is known to lack its scope. So
place the page first, and add features as you need them. The key is read from `Quilt4Net:ApiKey`; keep it in user secrets
or the environment.

```csharp
if (!string.IsNullOrEmpty(builder.Configuration["Quilt4Net:ApiKey"]))
{
    builder.AddQuilt4NetBlazorContent();
    builder.AddQuilt4NetRemoteConfiguration();
    builder.AddQuilt4NetHeartbeatReporting();
    builder.AddQuilt4NetNotifications();
}
```

**Use the Quilt4Net icon** in the menu, so the page is recognised in every application. Keep a copy of
[the picture](https://thargelion.net/assets/product-quilt4net.png) in `wwwroot`, and give it as `Image` in place of `Icon`:

```razor
<AuthorizeView Roles="@Tharga.Team.Blazor.Framework.Roles.Developer">
    <Authorized>
        <RadzenPanelMenuItem Text="Developer" Icon="code">
            <RadzenPanelMenuItem Text="Quilt4Net" Path="developer/quilt4net" Image="images/quilt4net.png" />
        </RadzenPanelMenuItem>
    </Authorized>
</AuthorizeView>
```

## Tell users what is new

A user who comes back after an update sees that there is something new, and can read what. Four parts do it:

| Part | Where | Shows |
|---|---|---|
| Badge | The title bar | The number of releases the user has not seen. Nothing when there are none |
| What is new | `/about/releases` | Those releases, newest first. When there are none, the notes of the running version |
| About | `/about`, last in the menu | The running version, and a link to What is new |
| Setting | The profile page | Turns the badge off. The page can still be opened from About |

- **Keep the badge apart from `TeamNotificationMenu`.** That one counts what waits for the user's decision. News waits for
  nobody.
- **A release is seen when the user opens the page**, not when they sign in. Otherwise the badge is gone before they looked.
- **A new user starts at the running version**, so nobody is met by the whole history.
- **Count up to the running version.** Notes may be posted before the version is deployed.

### Read the notes from Quilt4Net

The build posts the notes to [Quilt4Net](https://quilt4net.com), and the application reads them with `IReleaseNoteService`,
which `AddQuilt4NetBlazorContent` registers. The key needs the scope `release:read`. The package's
[README](https://www.nuget.org/packages/Quilt4Net.Toolkit) says how to post them. The Tharga.Team packages do not depend on
Quilt4Net, so the notes can come from elsewhere too.

```csharp
var news = await releaseNotes.GetRangeAsync(lastSeen, CurrentVersion, new ReleaseNoteQuery { Environment = environment.EnvironmentName });
```

With `Environment` set, only versions recorded as released there are counted. The versions must be SemVer, such as `1.4.0`.

A developer can check the posted notes on the **Release notes** tab of [the Quilt4Net page](#quilt4net-under-developer), where
versions that are not released yet show too.

### Remember what the user has seen

Quilt4Net does not keep this. Put it on your user entity, where it is deleted together with the user:

```csharp
public string LastSeenRelease { get; init; }
public bool HideReleaseBadge { get; init; }
```

Save `news.LatestVersion` once the page has the notes, and only when `news.HasNews`. An empty answer can also mean that
Quilt4Net did not answer, and the user would then miss the news.

The sample has all of it:
[`ReleaseNews.cs`](https://github.com/Tharga/Team/blob/master/Tharga.Team.Sample/Framework/ReleaseNews.cs) reads the notes and
remembers what was seen, and the parts are in
[`Components/WhatsNew`](https://github.com/Tharga/Team/tree/master/Tharga.Team.Sample/Components/WhatsNew).
