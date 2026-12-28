# Tharga.Team.Sample

A Blazor Server site that uses every Tharga.Team package, so each feature can be tried in one place. The menu on the
left and the cards on the home page list every page by area.

## Run it

- **MongoDB** on `mongodb://localhost:27017`. The sample creates its own database.
- **Sign-in** is Microsoft Entra ID, configured in `appsettings.json`. Put the client secret in user secrets:

  ```powershell
  dotnet user-secrets set "AzureAd:ClientSecret" "<secret>" --project Tharga.Team.Sample
  ```

- Start it with the `https` profile and open `https://localhost:7291`:

  ```powershell
  dotnet run --project Tharga.Team.Sample --launch-profile https
  ```

## The pages follow the UI guidelines

The menu and pages are arranged as [UI guidelines](https://team.tharga.net/articles/ui-guidelines.html) describes.
**Team → API** is its example of a page with tabs, and **Developer → Quilt4Net** shows the application's Quilt4Net
features. Without a key, the Quilt4Net page has its Connection tab alone. Set one to see the rest:

```powershell
dotnet user-secrets set "Quilt4Net:ApiKey" "<key>" --project Tharga.Team.Sample
```

**What is new** is counted in the title bar, listed on **About → What is new**, and turned off under **Profile**. Without
a key, the sample shows example releases. A new user starts at version 1.0.0 so that there is something to see; in your
own application, start them at the running version. The setting is `ReleaseNews:NewUserStartsAt`.

## Trying support

- **The side panel** on the right of every page is the member's side: the assistant, and support.
- **Support → AI assistant** chooses what the assistant answers the selected team with. Until a team chooses, it
  is the sample's built-in responder, a short script rather than an AI model, which says so in its answers.
- **System → Support desk** (Developer role) is the back office. Open it in a second window, write in the panel's
  Support tab, and answer from the desk: each side reads as a chat. It also lists what the assistant was asked and
  could not do; with the built-in responder, that is every question off its script.
- **Online, Away or Hidden** at the top of the desk is how you are shown to members. The panel's Support tab says
  "Support is online" while you are Online and have done something on the desk in the last ten minutes, and
  "Support will reply later" while you are Away or idle. Hidden lets you answer while members are told nothing about
  support. A message to support that nobody answers within a minute is followed by a note that we will get back to
  them; while you are away, at once.
- **What an answer took** is folded under each of the assistant's answers: the service calls and the tokens. The
  built-in responder estimates its tokens at about four characters each, so the line is filled; a real model reports
  its own count.

## Connect a team's mailbox

**Team → Team mail** shows the mail of the selected team's own mailbox. Until one is connected, the page shows the
commands to connect it, with the team's key filled in:

| Key, under `TeamMailServers:{teamKey}:` | What it is |
|---|---|
| `Imap:Host` | The mail server, such as `imap.example.org`. It must be on the internet and offer TLS. |
| `Imap:UserName`, `Imap:Password` | The mailbox's sign-in. Many providers want an app password here. |
| `Smtp:Host`, `Smtp:UserName`, `Smtp:Password` | The server to send through, such as `smtp.example.org`. |
| `FromAddress`, `FromName` | The sender. The address is needed to send. |
| `Folder` | The folder to read. `INBOX` when unset. |
| `ReadSince` | Mail received before this is not taken, such as `2026-12-01`. A day before the sample started when unset. |

- **It is read within a minute, without a restart**, and then every minute. The mailbox is only read: nothing in it is
  marked, moved or deleted.
- **Set `ReadSince` before the first read** if you want older mail. Changing it afterwards does not fetch what was passed by.
- **Use a mailbox you can show.** Its mail is copied to the sample's database and to
  `%LOCALAPPDATA%\Tharga.Team.Sample\mail`.
- **Test a mail server** on the same page tries settings, for reading and for sending, without saving them. No mail is
  sent.
- **Write as the team** on the same page previews a mail in the team's own look, and sends it to yourself. Without `Smtp:Host` it
  goes through the sample's own server, `UserMail:Smtp`. Outside production a mail is withheld unless `Email:Override:Address` is set, which then
  receives it.
- **To disconnect it**, remove `Imap:Host`. The mail already read stays.

## Connect Slack

With Slack connected, a support case opens a thread in your support channel, and a reply typed in that thread
appears on the case: in the side panel, on the support page and on the desk. The full guide is
[Slack threads](https://team.tharga.net/articles/support-cases.html#slack-threads); these are the steps for this
sample.

### Settings

The sample reads these from user secrets:

| Key | What it is |
|---|---|
| `Slack:BotToken` | The app's Bot User OAuth Token (`xoxb-…`). Outbound needs nothing more. |
| `Slack:Channel` | Where notifications go, such as `#activity`. |
| `Slack:SupportChannel` | Where a case opens its thread, such as `#support`. |
| `Slack:SigningSecret` | The app's Signing Secret. Needed to receive replies typed in Slack. |
| `Slack:CaseUrl` | Where a notification links to a case: `https://localhost:7291/support/{caseId}`, or your tunnel's address. |

```powershell
dotnet user-secrets set "Slack:BotToken" "xoxb-…" --project Tharga.Team.Sample
dotnet user-secrets set "Slack:SupportChannel" "#support" --project Tharga.Team.Sample
dotnet user-secrets set "Slack:SigningSecret" "<signing secret>" --project Tharga.Team.Sample
```

### Steps

1. **Create a Slack app** from the repository's `slack-app-manifest.json` (Slack API → Your Apps → Create New App
   → From an app manifest), install it to your workspace, and copy its token and signing secret into the settings
   above.
2. **Invite the bot** to both channels: `/invite @Tharga Support`.
3. **Run the sample.** Raise a case on the Support tab of the side panel: a thread opens in the support channel.
   That is the outbound half working.
4. **Give Slack a way in.** Slack cannot reach `localhost`, so a reply typed in Slack reaches the sample only through
   a public address. Start a tunnel to port 7291, for example:

   ```powershell
   devtunnel host -p 7291 --allow-anonymous      # Microsoft Dev Tunnels
   ngrok http https://localhost:7291             # or ngrok
   ```

5. **Point the app at it.** Slack app → Event Subscriptions → enable, and set the Request URL to
   `https://<your tunnel>/_tharga/support/slack/events`. Slack checks the address as you save it, and the sample
   answers the check, so a green tick means the whole way in works. Under *Subscribe to bot events*, add
   `message.channels`, or `message.groups` for a private support channel.
6. **Check it.** Reply in a case's thread. The sample's log shows
   `HTTP POST /_tharga/support/slack/events responded 200`, and the reply appears in the side panel while that
   conversation is open, and on the support page and the desk.

**A Slack app has exactly one Request URL.** If yours already points at a deployed site, replies go there and never
reach your machine: create a second app for local testing rather than moving the first one back and forth. A free
tunnel's address changes each time it starts, so set the Request URL again after restarting it, or use a persistent
tunnel.
