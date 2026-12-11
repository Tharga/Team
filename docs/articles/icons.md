# Team & user icons

The platform gives teams and users real icons/avatars beyond email-based Gravatar. It's built on two
pluggable seams — **storage** (where bytes live) and **sourcing** (where a displayed image comes from) —
each with a working built-in default, so it works out of the box and can be swapped per site.

## The two seams

### `IIconStore` — storage
Where icon bytes are saved: `SaveAsync(kind, ownerKey, bytes, contentType) → reference`, `LoadAsync`,
`DeleteAsync`. The reference (an id/URL) is what's persisted on the team/user record.

- **Built-in default: `MongoIconStore`** (in `Tharga.Team.MongoDB`) — registered automatically by
  `AddThargaTeamRepository`, no extra package. Bytes live in their own `Icon` collection (keyed by
  reference), never inlined into the hot `Team`/`User` documents.
- **Custom:** `o.AddIconStore<T>()` for Azure Blob, S3, an existing DMS, etc. A custom store wins over the
  built-in one.

### `IIconSource` — sourcing
Where a displayed image comes from. An `IIconResolver` runs the registered sources in order and returns
the first non-null image; when none match, the avatar renders **initials**. Built-in sources, in order:

1. **`StoredIconSource`** — an explicitly-set (uploaded) icon. Registered first, so a stored icon takes
   precedence.
2. **consumer sources** — `o.AddIconSource<T>()`, so a host can supply images from its own system.
3. **`GravatarIconSource`** — for users with an email (when enabled: by the site, or by the team the avatar is
   shown for, see [A team's own Gravatar choice](#a-teams-own-gravatar-choice)).
4. **`DefaultIconSource`** — a configured generic default image, if any.

Resolution: **stored icon → custom sources → Gravatar → default image → initials.**

## Options

### `IconOptions` (upload limits — startup)
| Property | Default | Meaning |
|---|---|---|
| `MaxBytes` | 256 KB | Max **stored** size, validated after processing. |
| `MaxUploadBytes` | 10 MB | Max **original upload** accepted for reading, before downscaling. |
| `MaxDimension` | 256 | Max width/height (px) an image processor downscales to. 0 disables. |
| `AllowedContentTypes` | png, jpeg, gif, webp, svg | Accepted image types. |

Configure via `o.Icon` on `AddThargaTeam`.

### `IconSettings` (display/behavior — runtime-adjustable)
Registered as a singleton, so a host can change these at runtime (the sample has a page that does):

| Property | Default | Meaning |
|---|---|---|
| `GravatarEnabled` | true | Use Gravatar as a fallback for users without an uploaded icon. |
| `GravatarStyle` | `identicon` | Gravatar default-image style. The set is `GravatarStyles.All` — bind to that rather than retyping it. |
| `DefaultUserIconUrl` | null | A generic default image for users (after/instead of Gravatar). |
| `AllowUserUpload` | true | Whether users can upload their own icon. |
| `AllowAdminUpload` | true | Whether admins (`users:manage`) can upload an icon for a user. |
| `AllowTeamOverride` | false | Whether each team may choose its own Gravatar setting. Startup code only: not stored, not on `<IconSettingsView />`. See [A team's own Gravatar choice](#a-teams-own-gravatar-choice). |

Configure initial values via `o.IconSettings`.

### Changing them from the application — `<IconSettingsView />`

Drop the component on a page and a holder of the **system `users:manage`** grant can change all of the above,
with a live preview of what each Gravatar style produces:

```razor
@attribute [Authorize]

<IconSettingsView />
```

- **The check is in `IIconSettingsService`, not the component.** A caller without the grant is refused by the
  service whatever the page renders; hiding the form is courtesy. `users:manage` rather than a scope of its
  own because it already authorizes setting a user's icon on their behalf, and a new scope is warranted when
  an operation is irreversible or crosses a tenant boundary — this is reversible presentation config.
- **Changes are audited** under the `iconsettings` feature, recording the values stored rather than merely
  that a save happened.
- **An unknown style is refused.** The value goes into a URL Gravatar interprets, so a typo would not fail
  anywhere — it would quietly serve the wrong default image to everybody.

**The preview forces Gravatar's default image (`f=y`).** Without that, an email that *has* a Gravatar returns
the account photo whatever style is asked for, so every tile renders identically and the picker reads as
broken. `blank` renders nothing by design and is labelled, so the empty tile is not mistaken for a failed
load. `GravatarIconSource.PreviewUrl(email, style)` builds it if you want your own picker.

### The site's settings persist

One record for the whole application: `IconSettings` is a singleton. A team's own Gravatar choice is kept apart from
it, see below.

Saving writes through `IIconSettingsStore` (default `MongoIconSettingsStore`, replaceable like `IIconStore`)
and applies the values to this instance immediately.

**A host that has never saved anything is unaffected**: nothing is stored, so what `o.IconSettings` configured
at startup stays in force. Once something *has* been saved, the stored value wins at the next start. That is
the point of persisting it, and the one behaviour worth knowing before you first press Save.

**On several instances**, the one that handled the save is correct at once; the others re-read on
`o.Blazor.IconSettingsRefreshInterval` (default **15 minutes**, `TimeSpan.Zero` to load once and never
re-read). The interval is long deliberately — it bounds only how long *other* instances can disagree about
avatar presentation, which is not worth a tighter poll. A store outage leaves the last known good values in
place rather than resetting them.

### A team's own Gravatar choice

Gravatar receives a hash of each user's e-mail address whenever their avatar is shown, so whether it is used is a
privacy choice. A host serving independent teams can let each team make it for its own members:

```csharp
builder.AddThargaTeam(o =>
{
    o.IconSettings.GravatarEnabled = false;    // the default, for every team that has not chosen
    o.IconSettings.AllowTeamOverride = true;   // each team may choose
});
```

- **The host decides whether teams may choose.** `AllowTeamOverride` is off by default and set in startup code only. It
  is not stored and not on `<IconSettingsView />`, because it follows the host's privacy terms and changes with a
  release. While it is off, every avatar follows the site's settings whatever a team saved, and a team cannot save one.
- **A team's choice** is `TeamIconSettings`: `GravatarEnabled` and `GravatarStyle`, each null to follow the site. It is
  read and changed through `ITeamIconSettingsService`, which requires `team:manage` on that team, and every change is
  audited under the `teamiconsettings` feature, against the team, with the values saved.
- **Where it applies.** An avatar follows the team it is shown for (`IconSubject.TeamKey`, `<UserAvatar TeamKey="…" />`).
  An uploaded picture still wins over Gravatar.

  | Where | Follows |
  |---|---|
  | A team's member list (`TeamComponent`, a team's members in `TeamsListView`) | That team |
  | Your own picture: the profile menu (`<LoginDisplay />`) and the profile page | The selected team |
  | Lists across teams (`UsersListView`, the support views) | The site |

- **The card.** `<TeamIconSettingsView />` shows the selected team's choice (or that of the team in `TeamKey`) with the
  same style previews as the site's settings, and says what turning Gravatar on shares. It renders nothing while the
  host does not let teams choose.

  ```razor
  <TeamIconSettingsView />
  ```

- **Storage.** `ITeamIconSettingsStore`; the built-in MongoDB store keeps one document per team that made a choice, in
  the `TeamIconSettings` collection (`ThargaTeamOptions.TeamIconSettingsCollectionName`), and purging a team removes it.
  Replace it like `IIconSettingsStore`. Without a store a choice lasts until the instance restarts.
- **On several instances**, each keeps the choices it has read and reads one again after
  `o.Blazor.IconSettingsRefreshInterval`; the instance that saved a choice applies it at once.

## Team icons

`ITeam.Icon` already exists on `TeamEntityBase`, so team icons need no entity change. A `team:manage`
holder sets a team icon from the team-management component (`TeamComponent` → the **Actions** button):
upload a file or point at an image URL (downloaded server-side). The operations —
`ITeamService.SetTeamIconAsync` / `ClearTeamIconAsync` — are gated by `team:manage` and audited
(`icon-set` / `icon-clear`); replacing or clearing deletes the previous blob. Rendered by `<TeamAvatar>`
(teams list, card title, team selector) with an initials fallback.

## User icons

Opt in by declaring `Icon` on your user entity (the same shape-based opt-in as `DirectoryId`/`LastSeen`):

```csharp
public record UserEntity : EntityBase, IUser
{
    public required string Key { get; init; }
    public required string Identity { get; init; }
    public required string EMail { get; init; }
    public string Name { get; init; }
    public string Icon { get; init; }   // opt in to user icons
}
```

> **Without that property, uploads are refused.** The reference write is a no-op on an entity that does
> not declare `Icon`, so an upload used to store the image bytes, silently discard the reference, and
> report success — an unchanged avatar, an orphan in the icon store, and nothing logged. Both
> `SetOwnIconAsync` and `SetUserIconAsync` now throw `NotSupportedException` naming the entity type,
> **before** any bytes are written. If you see it, declare the property.

### Forwarding `IIconStore` in a service subclass

`MongoIconStore` being registered by `AddThargaTeamRepository` is necessary but not sufficient.
`TeamServiceRepositoryBase` and `UserServiceRepositoryBase` take the store as an **optional** constructor
parameter, so a subclass that does not forward it receives `null` and every icon operation throws — even
though the store is correctly registered:

```csharp
public class UserService(
    IUserRepository<UserEntity> repository,
    IHttpContextAccessor httpContextAccessor,
    IIconStore iconStore = null)                       // accept it...
    : UserServiceRepositoryBase<UserEntity>(repository, httpContextAccessor, iconStore)   // ...and forward it
{
}
```

Omit the parameter and the failure reads as a registration problem, which sends you to look in the wrong
place. The exception text names both causes for that reason.

- **Self-service:** the profile page's **Change picture** action (`IUserService.SetOwnIconAsync` /
  `ClearOwnIconAsync`) lets a user upload their own icon as an alternative to Gravatar (gated by
  `IconSettings.AllowUserUpload`). The top-right profile avatar refreshes live.
- **Administrative:** on the users admin list, **Set icon** (`IUserService.SetUserIconAsync`, gated by
  `users:manage` + `IconSettings.AllowAdminUpload`) lets an admin set a user's icon.

Rendered by `<UserAvatar>` everywhere a user is shown (top-right menu, users list, member grids), which
resolves stored → Gravatar → initials.

## Serving endpoint

Stored icons are served at `GET /_tharga/icon/{reference}` to authenticated callers, with an immutable
cache header (the reference changes when the icon changes).

`UseThargaTeam` maps it for you. On the granular setup path, map it yourself — see below.

## The granular setup path

Hosts using `AddThargaAuth` + `AddThargaTeamBlazor` rather than the `AddThargaTeam` facade need no extra
icon registration: `AddThargaTeamBlazor` registers the whole chain (`IconSettings`, the icon sources,
`IIconResolver`, `AvatarChangeNotifier`). Configure it on the same options object the facade uses:

```csharp
builder.AddThargaTeamBlazor(o =>
{
    o.IconSettings.AllowUserUpload = false;
    o.Icon.MaxBytes = 512 * 1024;
    // o.AddIconStore<MyStore>();  o.AddIconSource<MySource>();
});

var app = builder.Build();
app.UseThargaAuth();
app.UseThargaTeamBlazor();   // maps GET /_tharga/icon/{reference}
```

`UseThargaTeamBlazor` is the counterpart to `AddThargaTeamBlazor`, mirroring `AddThargaAuth`/`UseThargaAuth`.
Skip it and avatars still render — stored icons simply 404, falling back to Gravatar or initials.

> **Upgrading from an earlier version?** The icon chain used to be registered only inside the facade, so
> `LoginDisplay` — which is in the layout and therefore renders on every page — threw on the granular path
> and took the Blazor circuit with it. `ValidateOnBuild` could not warn you, because Blazor resolves
> `@inject` properties at render time rather than through the constructor graph it walks. If you added a
> hand-rolled registration block to work around that, **delete it** now that the library registers the
> chain itself.

## Automatic squaring and downscaling — `Tharga.Team.Images`

Uploads larger than `IconOptions.MaxBytes` would be rejected. Add the optional **`Tharga.Team.Images`**
package to instead fit images within `MaxDimension` (256 px), **square them by padding the short side
with transparency**, and re-encode as PNG:

```csharp
builder.Services.AddThargaImageProcessing();
```

It registers an `IIconProcessor` (SkiaSharp) that the built-in store runs before validating/storing.
Formats it can't decode (e.g. SVG) pass through unchanged, as do images already square and within
bounds. Bring your own by registering a custom `IIconProcessor`.

The package carries its own Linux native assets, so there is nothing to install on the host and slim or
Alpine containers work as-is. **From 3.11 it uses SkiaSharp (MIT); 3.10 and earlier used ImageSharp**,
whose Six Labors Split Licence requires a paid licence for closed-source for-profit use above $1M annual
gross revenue — so if you held one on this package's account, you no longer need it. The processor type
was renamed `ImageSharpIconProcessor` → `SkiaIconProcessor` in the same release, which only affects code
that registered it by hand rather than calling `AddThargaImageProcessing()`. Output is unchanged.

### What squaring produces

**Content is never cropped and never upscaled.** The output side is
`min(max(width, height), MaxDimension)` — so an image that already fits is padded at its own size rather
than blown up to the box:

| Source | Output | Why |
|---|---|---|
| 1000×500 | 256×256 | scaled to 256×128, then padded |
| 100×50 | 100×100 | already fits, so padded only |
| 50×100 | 100×100 | tall sources take the same path |
| 300×300 | 256×256 | square, but larger than the box |
| 100×100 | unchanged | square and within bounds — the only pass-through case |

The point is avatar surfaces that reserve a square box: before squaring, each letterboxed a wide or tall
source in its own way. Cropping would square them too, and is precisely the failure to avoid — it takes
a face out of a portrait photo.

> [!IMPORTANT]
> **Behaviour change.** Output previously preserved the source aspect ratio, so a 1000×500 upload was
> stored as 256×128. New uploads are now squared. **Already-stored icons are not reprocessed** — there is
> no migration, and existing avatars keep their current shape until someone re-uploads.

**The upload dialogs say which behaviour is in effect.** Without a real processor the default is
`NoOpIconProcessor`, which does not resize, so the dialog reads *"Images larger than N MB are rejected"*
rather than promising processing that will not happen. Add the package and it switches to *"Images are
squared and downscaled automatically — the short side is padded, never cropped."*
`IconCapability.CanProcessImages(processor)` is the same check if you need it in your own UI.

## Quick start

```csharp
// Built-in Mongo store + Gravatar are automatic. Add downscaling and map admin/user upload to a role:
builder.Services.AddThargaImageProcessing();                 // optional: auto-downscale

builder.AddThargaTeam(o =>
{
    o.Icon.MaxDimension = 256;                               // resize target
    o.IconSettings.GravatarStyle = "identicon";              // or disable: o.IconSettings.GravatarEnabled = false
    o.ConfigureSystemRoles = roles => roles.Map("Developer", SystemUserScopes.Manage); // admin upload
});
```

Team icons work with no entity change; add `Icon` to your user entity for user icons.
