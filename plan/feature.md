# Feature: a mail category with its own sender

Issue: [Tharga/Team#657](https://github.com/Tharga/Team/issues/657). Branch: `feature/657-category-sender`.

## Goal

A host sends different kinds of user mail from different addresses of one mailbox, such as invoices from
`invoices@example.com` and everything else from `support@example.com`, and keeps the queue, retries, deduplication,
bounce handling and delivery status for all of it.

## Scope

1. `UserMailCategory` gets three optional properties: `FromAddress`, `FromName` and `ReplyTo`.
2. Sending uses them, each falling back on its own:

   | | Used, first one set wins |
   |---|---|
   | From address | category, `UserMailOptions.Mail.FromAddress` |
   | From name | the mail's `FromName`, category, `UserMailOptions.Mail.FromName` |
   | Reply-To | the mail's `ReplyTo`, category, `UserMailOptions.ReplyTo` |

3. The preview of a staff message shows the sender the mail will have.
4. A malformed value stops the host at registration, like the other category checks.
5. Docs, READMEs, sample, and version 4.21 (4.20 is released and this adds public API).

## How the code differs from the issue's proposal

- The issue names `UserMailComposer` as the place. It decides the sender for **previews** only; the mail itself gets
  its sender in `UserMailDispatcher`. Both change, through one shared rule, so a preview cannot disagree with the mail.
- A single mail can already carry a `FromName` and a `ReplyTo`. Those stay the most specific and win over the category.
- The mail log needs no change: it already records the address and Reply-To each mail was sent with.

## Decisions

- **The sender is decided when the mail is sent,** like the recipient's address and choice, so changing a category's
  sender applies to mail already queued.
- **The global `Mail.FromAddress` stays required.** Without it nothing is sent, as today.
- **A refused sender is a failed send.** If the server does not let the account send as the category's address, the mail
  is retried and then fails with the server's reason in the log. It does not silently go out from the global address.
- **Reply-To falls back to the global one** even when the category has its own From address, as the issue asks. A host
  that wants replies at the category's address sets `ReplyTo` to it. The docs say so.
- **The envelope sender follows the From address,** as it does for support's send-as addresses, so bounces go to the
  category's address. They are matched by `Message-ID`, so they are recorded when that address is delivered to a mailbox
  support reads and whose `Recipients` filter accepts it.

## Out of scope

- The built-in categories `account` and `service`: a host cannot configure them today, and they use the global sender.
- Contact mail, which has its own sender in `ContactMessageOptions`.
- A separate SMTP account per category.

## Target architecture

Neutral: three optional values on an existing record in `Tharga.Team`. No new service, package, port or authorization.

## Acceptance criteria

- A category with its own From address sends with it; one without sends with the global one, exactly as before.
- From name and Reply-To do the same, each independently of the others.
- A mail's own `FromName` and `ReplyTo` still win over the category's.
- The mail log records the address and Reply-To actually used.
- The preview shows the same From and Reply-To as the sent mail.
- A malformed From address, From name or Reply-To is refused at registration, naming the category.
- Unsubscribe headers, footer and link are the same for a category with its own sender.
- Clean `--no-incremental` build with no warnings; full suite passes; test count read.

## Done when

The criteria are met, the user has tested, and the PR `Closes #657` is open.
