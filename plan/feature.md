# Feature: background work that runs as a member

Issue: [Tharga/Team#655](https://github.com/Tharga/Team/issues/655). Branch: `feature/655-act-as-member`.

## Goal

A hosted service, message handler or scheduled job can do work on a member's behalf through the same checked services a
request uses. The member's access decides what is allowed, and the audit log says it was done for them in the background.
Today such a call is refused, so hosts read the stores directly or replace `ITeamPrincipalAccessor`.

## API

One server-side service in `Tharga.Team`, implemented in `Tharga.Team.Service` (name open):

```csharp
public interface IBackgroundMemberScope
{
    Task RunAsAsync(string teamKey, string userKey, Func<Task> work);
}
```

```csharp
await members.RunAsAsync(batch.TeamKey, batch.StartedByUserKey, async () =>
{
    await cases.ContinueAsync(batch.TeamKey, batch.Id);   // checked as that member
});
```

## Decisions

- **The caller names a member, not a principal.** The issue proposes `ActAs(ClaimsPrincipal)`. With that, any server code
  could hand in a principal holding more than the member does, and one built when the batch started would keep access the
  member has since lost. Naming the team and the user lets the toolkit build the principal, so neither can happen.
- **A delegate, not an `IDisposable`.** Looking the member up is asynchronous, and an async method cannot set an ambient
  value for its caller. With a delegate the member is checked before the work starts, and the scope cannot be left open.
- **Only what the member holds in that team:** access level, tenant roles and scope overrides, through `TeamGrantResolver`.
  No system scopes and no app roles: those come with a sign-in and are not stored. So access by consent does not work
  here either; only members can be acted for.
- **Refused for the same reasons as a personal API key:** not a member, suspended, no access level, user gone or disabled.
  `ApiKeyAuthenticationHandler` has that rule; it moves to one shared place that both use.
- **Losing access stops the work.** The member is looked up again when the last answer is older than 10 seconds, through the
  same team cache a request uses. The next checked call is then refused with `UnauthorizedAccessException`.
- **The team entry guard is not asked.** `ITeamEntryGuard` is documented as being for interactive sessions, and it judges what
  a sign-in proved, which background work has none of. API keys are treated the same way. A host that wants its rule here
  asks it before starting. **This is the one place the result can differ from a request.**
- **Never in a request or a circuit.** `RunAsAsync` throws there, since there is already a caller. Inside the scope a request
  or circuit that does exist always wins over the member.
- **One member at a time.** The same member and team may nest; another throws.
- **Work left running after the scope has ended acts as nobody.** Everything started inside shares one holder, which is emptied
  at the end, as `AuditCircuitCaller` does.
- **Marked `[EditorBrowsable(Never)]`,** as `IUserMailQueue` is: the call is not itself checked, so the analyzer (`TTEAM001`)
  and the architecture tests report a component, controller or MCP provider that injects it.

## Who the caller is, in every place that asks

Each of these must agree, or a call is allowed as the member and recorded or resolved as somebody else:

1. `ITeamPrincipalAccessor`: both implementations, `HttpContextTeamPrincipalAccessor` and `BlazorTeamPrincipalAccessor`.
2. `IUserService.GetCurrentUserAsync()` without a principal (`UserServiceBase.GetClaims`), which about 40 services use. The
   member must not be marked as active, renamed or given a directory id by it.
3. Audit: `ScopeProxy`, `AccessLevelProxy` and `AuditHelper` each map a sign-in to a source. The three become one.

A host's own `ITeamPrincipalAccessor` or `IUserService` does not know the scope. The docs say so.

## Audit

Entries name the member (`CallerType.User`, their subject and access level) with `CallerSource.Background`. When the host has
also declared an `AuditActor`, its correlation id is used, so a job's entries still group; the caller stays the member.

## Target architecture

Towards it, or neutral. Rule 2, one enforcement point: the checked services stay the only place that authorizes, and the rule
for "may this person still act" goes from one private copy to one shared copy. Rule 6: the claims are issued on the server and
the authentication type says where they came from. No new package.

## Acceptance criteria

- A checked team service called inside the scope is allowed or refused as for that member in a request, per access level,
  tenant role and scope override, and refused for any other team. `[RequireAccessLevel]` services too. A service that goes by
  membership itself, such as one listing the caller's own teams, answers for all of theirs, as in a request.
- A system service is refused, also for a member whose app roles would allow it when signed in.
- A member removed, suspended, downgraded or disabled during the work is refused within 10 seconds.
- Outside the scope, in a request and in a circuit, nothing changes: every existing test passes unchanged.
- Starting it in a request or circuit, or for a second member inside the first, throws.
- It flows through `await` and parallel work; two scopes side by side do not see each other; work outliving the scope is refused.
- Entries written by the proxies, the decorators and `IAuditEntryFactory` all name the member with source `Background`.
- The member's last seen, name and directory id are untouched.
- A personal API key is refused exactly as before.
- Clean `--no-incremental` build with no warnings; full suite passes; test count read.

## Done when

The criteria are met, the sample job shows it, the user has tested, and the PR `Closes #655` is open.
