# Consent can carry tenant roles (#673)

## Goal
A team can consent to a defined set of permissions instead of only an access level: the consented tenant roles' scopes
are added to the consented level's. With `AccessLevel.Custom` they are the whole grant.

## Scope
- `ITeam.ConsentedTenantRoles`, returned by `TeamConsent.Resolve`; a temporary consent replaces and restores them.
- `SetTeamConsentAsync(teamKey, consentedRoles, accessLevel, consentedTenantRoles)`, gated as the call without roles.
- One rule for people (Blazor, REST, MCP) and system API keys.
- Audit key `ConsentTenantRoles`.
- Validation of the roles an edit adds: the role exists, and the caller holds its scopes (Owner and Administrator exempt).
- The same ceiling on scopes added to a custom role, so consented `team:manage` cannot widen itself.
- A role picker in the consent control, off until the host turns it on.

## Decided with the user (option A)
The existing member ceiling stays. Consented support staff manage only members holding no more than they do. Documented.

## Acceptance criteria
- Custom plus a role grants exactly the role's scopes, to a person and to a system key alike.
- A team without the field behaves as before.
- Setting consent without tenant roles clears them; clearing consent clears them.
- An approved access request replaces them for the window, and they are back after it.
- A caller below Administrator cannot consent to, or put in a custom role, a scope they do not hold.

## Done condition
Full suite green on both frameworks, clean build without warnings, docs updated, the user has tested.
