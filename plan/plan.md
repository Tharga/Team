# Plan: consent-tenant-roles (#673)

- [x] 1. Contract and rule: `ITeam`, `TeamSummary`, `ConsentInForce`, `TemporaryConsent`, `TeamAccessApproval`, `TeamGrantResolver`, `TeamContextResolver`
- [x] 2. Setting it: the services, the store, the audit
- [x] 3. Checks: roles exist, the ceiling on consented roles and on custom roles
- [x] 4. MCP team resource
- [x] 5. The role picker
- [x] 6. Docs and the version note
- [~] 7. Full suite (21,282 passed) and clean build (no warnings) done; push for testing

## Decisions made on the way

- **Consent level and approvals follow the ceiling too.** Staff with `apikey:manage` could make a key holding `team:manage`,
  which counts as the team's own, and have it consent at Administrator. So below Administrator nobody consents to, or
  approves, more than they hold. Beyond the approved plan; state it in the pull request.
- **Invitations.** Staff with `member:manage` could copy a pending Administrator's link, be mailed it by inviting themselves
  under that person's name, or renew an invitation carrying more. All three are closed, and the link sent after inviting is
  looked up by address.
- **Not done:** `GetTeamAsync` and `GetMembersAsync` still return invitation codes to anybody with `team:read`, which matters
  to a host that passes them on over its own API. The invite dialog does not offer Custom.

## Last session

Steps 1 to 6 done. Next: the user tests in the sample (consent at Custom with the Helpdesk role), then the pull request.
README changes are made.
