# Mission: Tharga.Team

Team management infrastructure: Tharga.Team, Tharga.Team.Service, Tharga.Team.MongoDB, Tharga.Team.Blazor.

- **Type**: Tool

- **CI**: GitHub Actions

## Issue tracker

| | |
|---|---|
| System of record | github |
| Role | - |
| q4n team | - |
| q4n server | - |
| q4n key | - |
| GitHub | `Tharga/Team` (public) |
| Jira | - |
| Backlog file | history only: `$DOC_ROOT/Tharga/Toolkit/Team.md` |
| Routes | - |

New work, findings and in-code TODOs are filed as GitHub issues on this repository. The backlog file is history. Where other projects file requests for this repository is listed in shared instructions → *Feature Requests* → *Where each project takes requests*.

A NuGet library: GitHub issues have been the backlog and incoming requests since 2026-10-15, and the remaining backlog rows moved to issues on 2026-10-26. Plans are file-based (`plan/` on the feature branch).

## Workflow Overrides

- The PR description is used for **release notes** — write it at a level suitable for package consumers (what changed, why, how to use it). Avoid internal implementation details.
- **Any new public API is a minor version, not only a breaking change** (overrides *Coding Guidelines* → "Suggest bumping of minor version when compatibility is broken"). A patch carries fixes only, so a consumer can take it unattended. A pull request that adds public API (a type, member, parameter or text key) or changes it raises `MAJOR_MINOR` in `.github/workflows/build.yml` and adds a note there, unless that minor has not been released yet. The rule and its history are in that file (Tharga/Team#628).
- **A new member on a public interface goes under "Breaking for implementers"** in the PR description, naming the interface and each member, so an implementer (a decorator, a host's own store) knows what to add before taking the update. Keep such members abstract: no default implementation that forwards or throws, so an implementer has to decide how its own rule applies.

## Priority — which case to pick next

When choosing what to work on, in this order:

1. **Security and authorization.** Anything where the toolkit grants access it should not, or refuses
   access it should, comes first regardless of who asked. It is the one class of defect a consumer cannot
   work around and may not notice.
2. **Anything a consumer cannot work around**, whoever filed it — a defect that blocks a consuming
   product outranks internal work. No consumer is named or ranked above another here; rank the request,
   not the requester.
3. **Everything else** — other Tharga projects' requests, then internal work.

Within a tier, a request someone actually filed outranks internal work. Say which tier a suggestion comes
from when proposing what to do next, so the ordering is visible rather than implied.

## Design Direction

The **target architecture** is defined in `$DOC_ROOT/Tharga/plans/Toolkit/Platform/architecture-v4.md`
(visual version: https://claude.ai/code/artifact/d94d3339-89b9-4080-b931-3fbfb42e7163). It is a goal to steer
by, **not a scheduled rewrite** — nothing in it is planned work.

**Read it before designing anything new**: a new service, a new package, a new contract, a new component, or
any change to authorization or persistence. Then:

- **Every change must move towards it or be neutral to it.** Never away from it.
- **Build towards it, but not ahead of consumers.** Work that only moves towards the target waits behind
  blockers other projects are actually waiting on. The exception is a rebuild the target genuinely
  requires: if reaching v4 would mean tearing out something we are about to build anyway, do that part
  now rather than twice — and say which of the two it is when proposing it.
- **Do not build on spec.** Adding structure that only serves the target — a port with one implementation, a
  client with no endpoints to call — repeats the mistake the target exists to correct. Take changes that are
  correct on their own terms today and happen to point the right way.
- **When a change would work against it, say so and propose the alternative** rather than proceeding.

The six rules, in short — the full statement and reasoning are in the document:

1. Operations, not CRUD, at every boundary.
2. One enforcement point: invariants and authorization live in the domain, nowhere else.
3. Contracts serialize by construction — no generic methods, no interface returns, no `IAsyncEnumerable`.
4. Ports speak the domain's language, never the store's.
5. The port expresses atomicity — any invariant spanning writes needs a transaction.
6. Claims are issued server-side and carry their provenance.

Concrete things that count as working against it: putting a rule where an untrusted caller could reach around
it; adding a second place that authorizes; giving a UI component a server-only dependency; inheriting a store
type into a contract or port; adding a package that quarantines no dependency and has one implementation.

**Revisit the stance** — clean-slate v4 rather than incremental — only if a consumer arrives with a hard date
for WebAssembly or a desktop client. Until then, incremental wins.

## External References

The maintainer's private notes, under `$DOC_ROOT`. A contributor works without them, from `CONTRIBUTING.md` (see *Maintainer or contributor* in `.claude/CLAUDE.md`).

- **Shared instructions**: `$DOC_ROOT/Tharga/shared-instructions.md`
- **Target architecture**: `$DOC_ROOT/Tharga/plans/Toolkit/Platform/architecture-v4.md` — read before designing new surface; see Design Direction above
- **Plan directory**: `$DOC_ROOT/Tharga/plans/Toolkit/Platform`
- **Backlog** (history only; open work is GitHub issues): `$DOC_ROOT/Tharga/Toolkit/Team.md`
- **Incoming requests**: `$DOC_ROOT/Tharga/Requests.md` — check sections "Tharga.Team" and "Tharga.Team — MCP" on startup (renamed from "Tharga.Platform" 2026-07-28; individual entries below those headings still say Platform in their prose, which is historical and correct for when they were written).
