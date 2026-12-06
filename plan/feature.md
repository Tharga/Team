# Feature: a notice mail can be turned off from the mail itself (#626)

## Goal

A user who receives an automatic notice by mail can turn that notice off from the mail, even when the
notice's mail category is required.

## Why

The footer with its unsubscribe link, and the `List-Unsubscribe` headers, come from the mail's *category*
(`UserMailFooter.ForAsync`), and a required category gets none. A host that makes its notice category
required, so that each notice's own switch decides rather than the category's, therefore sends notice
mails, the daily summary among them, with no way out in the mail at all. Each of those notices can still be
turned off in the user's notice settings; the mail just never says so, nor offers a link.

## Scope

- **The way out turns off the notice, never the category.** A notice that can be turned off
  (`UserNoticeType.Required == false`) carries its own way out; a required notice carries none, as now.
- **A mail about one notice** (one occurrence, or several of the same notice together): a footer that says
  why it came, a link that turns that notice off, and a link to the user's notice settings
  (`UserMailOptions.PreferencesPath`). `List-Unsubscribe` and `List-Unsubscribe-Post` point at the same
  one-click link.
- **The daily summary:** a link under each notice's heading that turns that notice off, and a footer that
  says why the summary came and links to the notice settings. No `List-Unsubscribe` header, because one
  header cannot name several notices and one click must not turn off several notices at once.
- **The link:** a token of its own (its own Data Protection purpose, so it can never stand in for a
  category's or a contact's token), naming one user and one notice, answered at the existing unsubscribe
  path: GET asks and changes nothing, POST turns the notice off, one-click POST (RFC 8058) likewise. The
  change goes through the same rules as a choice made in the settings (the team defaults in force, the
  deviation stored), and is audited as an unsubscribe.
- **A notice in an optional category** keeps today's category footer. Out of scope: changing that.

## Acceptance criteria

- A mail about one notice that can be turned off has the footer and both headers, in text and HTML, also
  when its category is required; a required notice's mail has none.
- The daily summary has one turn-off link per notice that can be turned off, under its heading, the footer,
  and no `List-Unsubscribe` header.
- GET on a notice link changes nothing; POST and one-click POST turn exactly that notice off for exactly
  that user, idempotently, audited.
- A notice token is refused where a category or contact token is expected, and the other way round; an
  altered token, one of another version, or one naming a required or unknown notice is refused.
- A preview shows the footer with a link that turns off nothing.
- The notices article and the email README say what a notice mail carries.

## Done when

All the above is covered by tests, the full suite passes on `net10.0` and `net11.0`, the docs are updated,
and the PR is open.
