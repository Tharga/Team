# Feature: sign-out tells Entra whose session is leaving (#601)

## Goal

With `FederatedSignOut` on, `/logout` sends the browser to the provider's end-session endpoint with
`post_logout_redirect_uri` and `state`, but with neither `logout_hint` nor `id_token_hint`. Entra (External ID in
the report) then asks which account to sign out and, after the pick, stays on its own "signed out" page instead of
returning to the app. Microsoft.Identity.Web (4.18) does not add a hint either.

When the signed-in principal carries Entra's `login_hint` claim, the end-session request sends it as `logout_hint`:
Entra signs that session out without asking and returns to the app.

## Scope

- `AddThargaAuth`: a post-configure of the OpenID Connect options that wraps
  `OnRedirectToIdentityProviderForSignOut`. The handler already there (Microsoft.Identity.Web's, a host's) runs
  first; then, when the principal has a `login_hint` claim and no earlier handler set `logout_hint`, it is set.
  - Post-configure, so it runs after every configure action, whichever order the host registered them in.
  - A `logout_hint` already on the message is kept: a host that sets its own wins.
  - A response an earlier handler already handled is left alone.
- No option: without the claim nothing changes, and the claim exists only to be sent back as this hint.
- Docs (`implementation-guide.md`):
  - *Redirect URIs on the app registration*: add the `login_hint` optional claim (Token configuration, ID token),
    and what is seen without it.
  - The "Still here?" sign-out paragraph says the provider "takes its hint from" the cookie. That is only true
    with the claim; say so.
- Not in scope: `id_token_hint`. It needs the ID token saved in the cookie (`SaveTokens`), which makes every cookie
  larger for a hint the claim already gives.

## Acceptance criteria

- With `login_hint` on the principal, the sign-out redirect carries `logout_hint` with that value.
- Without the claim, or with no signed-in user, the request is unchanged.
- A handler registered before it (by a host or Microsoft.Identity.Web) still runs, and a `logout_hint` it set is kept.
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #601 is closed through it.
